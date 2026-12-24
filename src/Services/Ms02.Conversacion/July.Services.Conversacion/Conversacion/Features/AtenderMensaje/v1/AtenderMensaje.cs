using System.Security.Cryptography;
using System.Text;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Logging;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>Devuelve <c>false</c> si el mensaje ya se había atendido.</summary>
public sealed record AtenderMensajeComando(MensajeRecibido Mensaje) : ICommand<bool>;

/// <summary>
/// <c>July.atender()</c> (CU-08 flujo 1, pasos 5 a 34 y A2, A5 a A11): según <c>ultimo_paso</c> decide el
/// siguiente. No guarda: lo hace el consumidor junto con el outbox y el inbox. Los dobles efectos en MS-04 y
/// MS-05 se pueden repetir sin duplicar nada.
/// </summary>
public sealed partial class AtenderMensajeManejador(
    IConversacionRepositorio conversaciones,
    IPlantillaRepositorio plantillas,
    IParametroRepositorio parametros,
    IProspectos prospectos,
    ILeads leads,
    IComprension comprension,
    ICatalogoLineas catalogo,
    Salida salida,
    IEventPublisher publicador,
    CifradorColumna cifrador,
    ILogger<AtenderMensajeManejador> registro
) : ICommandHandler<AtenderMensajeComando, bool>
{
    private const string Acepto = "Acepto";
    private const string NoAcepto = "No acepto";
    private const string Si = "Sí";
    private const string No = "No";
    private const string VolverAlMenu = "Volver al menú";

    public async Task<Result<bool>> HandleAsync(AtenderMensajeComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var entrada = comando.Mensaje;
        if (await conversaciones.ExisteMensajeAsync(entrada.IdExterno, cancelacion).ConfigureAwait(false))
        {
            return false;
        }

        var prospecto = await IdProspectoAsync(entrada, cancelacion).ConfigureAwait(false);
        var conversacion = await conversaciones
            .BuscarAbiertaAsync(prospecto, entrada.Canal, cancelacion)
            .ConfigureAwait(false);
        var nueva = conversacion is null;
        conversacion ??= Conversacion.Abrir(
            prospecto,
            entrada.Canal,
            entrada.HuellaSesion is null ? null : Convert.FromHexString(entrada.HuellaSesion),
            entrada.FechaHora
        );
        var derivada = conversacion.Estado == EstadoConversacion.Derivada;
        conversacion.RegistrarMensaje(
            Mensaje.Crear(
                Emisor.Prospecto,
                entrada.Tipo,
                entrada.Contenido,
                entrada.FechaHora,
                entrada.Opciones,
                entrada.Adjuntos,
                entrada.IdExterno,
                colaboradorDestino: derivada ? conversacion.IdAsesorAsignado : null
            )
        );
        var turno = new Turno(
            conversacion,
            new(entrada.TelefonoCifrado, entrada.HuellaSesion),
            entrada.Tipo,
            entrada.Contenido,
            // En un botón, MS-01 trae el identificador en las opciones y el título en el contenido.
            entrada.Opciones.Count > 0
                ? entrada.Opciones[0]
                : entrada.Contenido
        );

        if (nueva)
        {
            conversaciones.Agregar(conversacion);
            await AbrirAsync(turno, entrada, cancelacion).ConfigureAwait(false);
        }
        else if (derivada)
        {
            await DerivadaAsync(turno, cancelacion).ConfigureAwait(false);
        }
        else
        {
            await DecidirAsync(turno, cancelacion).ConfigureAwait(false);
        }

        return true;
    }

    private static Guid IdDeterminista(string origen) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(origen)).AsSpan(0, 16));

    private static bool Es(string eleccion, string opcion) =>
        PlantillaMensaje.Palabras(eleccion).SequenceEqual(PlantillaMensaje.Palabras(opcion));

    private static bool PideRetiro(string texto)
    {
        var palabras = PlantillaMensaje.Palabras(texto).ToList();
        return palabras.Exists(p => p is "consentimiento" or "autorizacion")
            && palabras
                .Where(
                    (p, i) =>
                        (
                            p.StartsWith("retir", StringComparison.Ordinal)
                            || p.StartsWith("revoc", StringComparison.Ordinal)
                        )
                        && !(i > 0 && palabras[i - 1] == "no")
                        && !(i > 1 && palabras[i - 2] == "no" && palabras[i - 1] is "quiero" or "deseo")
                )
                .Any();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "MS-03 no respondió ({Tipo}).")]
    private static partial void SinComprension(ILogger registro, string tipo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "MS-08 no respondió ({Tipo}).")]
    private static partial void SinCatalogo(ILogger registro, string tipo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo consultar la condición de socio ({Tipo}).")]
    private static partial void SinConsultaSocio(ILogger registro, string tipo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sin valor vigente para {Clave}: no se responde.")]
    private static partial void SinParametro(ILogger registro, string clave);

    /// <summary>MS-04 devuelve el prospecto que ya tenga ese teléfono; en la web la sesión fija el identificador.</summary>
    private async Task<Guid> IdProspectoAsync(MensajeRecibido entrada, CancellationToken cancelacion)
    {
        var web = entrada.Canal == TipoCanal.Web;
        var telefono = web ? null : cifrador.Descifrar(Convert.FromBase64String(entrada.TelefonoCifrado!));
        var id = IdDeterminista(web ? $"web:{entrada.HuellaSesion}" : $"mensaje:{entrada.IdMensaje}");
        var prospecto = await prospectos.CrearAsync(id, entrada.Canal, telefono, cancelacion).ConfigureAwait(false);
        return prospecto.IdProspecto;
    }

    /// <summary>Pasos 5 a 18.</summary>
    private async Task AbrirAsync(Turno turno, MensajeRecibido entrada, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        c.EtiquetarOrigen(entrada.CampanaEtiqueta, entrada.CampanaCodigo);
        await publicador
            .PublishAsync(new ConversacionIniciada(c.IdConversacion, c.IdProspecto, c.Canal), cancelacion)
            .ConfigureAwait(false);

        // La etiqueta llega de la URL y puede traer cualquier cosa: al aviso solo va el código reconocido.
        var origen = c switch
        {
            { CampanaCodigo: { } codigo } => $"campaña {codigo}",
            { CampanaEtiqueta: null } => "origen directo",
            _ => "campaña no reconocida",
        };
        await AvisarAsync(
                RolColaborador.Marketing,
                null,
                $"Nueva conversación por {ValorCls.De(c.Canal)}: {origen}.",
                cancelacion
            )
            .ConfigureAwait(false);
        await PedirConsentimientoAsync(turno, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Tras el traspaso July no responde; solo atiende el retiro del consentimiento (regla R2).</summary>
    private async Task DerivadaAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        await AvisarAsync(
                null,
                c.IdAsesorAsignado,
                $"Nuevo mensaje en la conversación {c.IdConversacion}.",
                cancelacion
            )
            .ConfigureAwait(false);
        if (
            turno.Tipo == TipoMensaje.Texto
            && c.UltimoPaso != Pasos.Retirado
            && !string.IsNullOrWhiteSpace(turno.Texto)
        )
        {
            var intencion = await DetectarAsync(c, turno.Texto, cancelacion).ConfigureAwait(false);
            if (intencion.Intencion == Intencion.RetirarConsentimiento)
            {
                await RetirarAsync(turno, cancelacion).ConfigureAwait(false);
            }
        }
    }

    private async Task DecidirAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;

        // Solo se entiende texto: se repite el paso.
        if (turno.Tipo is not (TipoMensaje.Texto or TipoMensaje.Plantilla) || string.IsNullOrWhiteSpace(turno.Texto))
        {
            await DecirAsync(turno, "Por ahora solo puedo leer mensajes de texto.", null, cancelacion)
                .ConfigureAwait(false);
            await RepetirAsync(turno, cancelacion).ConfigureAwait(false);
            return;
        }

        switch (c.UltimoPaso)
        {
            case Pasos.Aviso:
                await ResponderAvisoAsync(turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.MenuBasico or Pasos.Retirado:
                await SinConsentimientoAsync(turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.ConfirmarLinea when Es(turno.Eleccion, Si) || Es(turno.Eleccion, "si"):
                await RegistrarLeadAsync(turno, c.LineaPropuesta!, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.ConfirmarLinea when Es(turno.Eleccion, No):
                await OfrecerLineasAsync(turno, await LineasAsync(cancelacion).ConfigureAwait(false), cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.ElegirLinea when await LineaElegidaAsync(turno, cancelacion).ConfigureAwait(false) is { } linea:
                await RegistrarLeadAsync(turno, linea.Codigo, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Derivada when Es(turno.Eleccion, VolverAlMenu):
                await MostrarMenuAsync(turno, cancelacion).ConfigureAwait(false);
                break;
            default:
                await SegunIntencionAsync(turno, cancelacion).ConfigureAwait(false);
                break;
        }
    }

    /// <summary>Pasos 19 a 24 y 19e a 24e. Antes de aceptar, el texto no sale de MS-02 (regla R1).</summary>
    private async Task ResponderAvisoAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        if (Es(turno.Eleccion, Acepto))
        {
            await prospectos
                .RegistrarConsentimientoAsync(c.IdProspecto, true, c.VersionAviso!, cancelacion)
                .ConfigureAwait(false);
            await MostrarMenuAsync(turno, cancelacion).ConfigureAwait(false);
        }
        else if (Es(turno.Eleccion, NoAcepto))
        {
            await prospectos
                .RegistrarConsentimientoAsync(c.IdProspecto, false, c.VersionAviso!, cancelacion)
                .ConfigureAwait(false);
            c.GuardarAvance(Pasos.MenuBasico);
            await MostrarMenuBasicoAsync(turno, cancelacion).ConfigureAwait(false);
        }
        else
        {
            await PedirConsentimientoAsync(turno, cancelacion).ConfigureAwait(false);
        }
    }

    /// <summary>Desde 1·24e y 1·37k: solo información general, sin MS-03.</summary>
    private async Task SinConsentimientoAsync(Turno turno, CancellationToken cancelacion)
    {
        if (Es(turno.Eleccion, Acepto))
        {
            var aviso = await ObligatoriaAsync(TipoPlantilla.AvisoPrivacidad, cancelacion).ConfigureAwait(false);
            if (aviso.Version == turno.Conversacion.VersionAviso)
            {
                await ResponderAvisoAsync(turno, cancelacion).ConfigureAwait(false);
            }
            else
            {
                await PedirConsentimientoAsync(turno, cancelacion).ConfigureAwait(false);
            }

            return;
        }

        if (await RespuestaFrecuenteAsync(turno.Texto, cancelacion).ConfigureAwait(false) is { } respuesta)
        {
            await DecirAsync(turno, respuesta, null, cancelacion).ConfigureAwait(false);
        }

        await MostrarMenuBasicoAsync(turno, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 25 a 28 y A5 a A8.</summary>
    private async Task SegunIntencionAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var paso = c.UltimoPaso;
        var detectada = await DetectarAsync(c, turno.Texto, cancelacion).ConfigureAwait(false);
        if (detectada.Intencion == Intencion.RetirarConsentimiento)
        {
            await RetirarAsync(turno, cancelacion).ConfigureAwait(false);
            return;
        }

        // Ya hay un asesor avisado: el mensaje queda en el historial y no se repite la derivación.
        if (paso == Pasos.Derivada)
        {
            return;
        }

        switch (detectada.Intencion)
        {
            case Intencion.HablarConAsesor:
                await DerivarAsync(turno, cancelacion).ConfigureAwait(false);
                return;
            case Intencion.PreguntaFrecuente:
                if (await RespuestaFrecuenteAsync(turno.Texto, cancelacion).ConfigureAwait(false) is { } respuesta)
                {
                    await DecirAsync(turno, respuesta, null, cancelacion).ConfigureAwait(false);
                }
                else if (paso == Pasos.Registrado)
                {
                    await RepetirAsync(turno, cancelacion).ConfigureAwait(false);
                }
                else
                {
                    await MostrarMenuAsync(turno, cancelacion).ConfigureAwait(false);
                }

                return;
        }

        // Con el lead registrado, lo demás lo atiende el flujo 2 (SCRUM-9).
        if (paso == Pasos.Registrado)
        {
            await RepetirAsync(turno, cancelacion).ConfigureAwait(false);
            return;
        }

        var lineas = await LineasAsync(cancelacion).ConfigureAwait(false);
        if (
            detectada is { Intencion: Intencion.Credito, LineaCodigo: { } codigo }
            && lineas.FirstOrDefault(l => l.Codigo == codigo) is { } linea
        )
        {
            c.ProponerLinea(linea.Codigo, turno.Texto);
            await ConfirmarLineaAsync(turno, linea, cancelacion).ConfigureAwait(false);
            return;
        }

        // Sin catálogo, lo escrito al elegir o confirmar es un nombre de línea: no reemplaza la necesidad.
        if (lineas.Count > 0 || paso is not (Pasos.ElegirLinea or Pasos.ConfirmarLinea))
        {
            c.ProponerLinea(null, turno.Texto);
        }

        await OfrecerLineasAsync(turno, lineas, cancelacion).ConfigureAwait(false);
    }

    private async Task<IntencionRespuesta> DetectarAsync(
        Conversacion conversacion,
        string texto,
        CancellationToken cancelacion
    )
    {
        IntencionRespuesta detectada;
        try
        {
            detectada = await comprension
                .DetectarAsync(conversacion.IdConversacion, texto, cancelacion)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // Solo el tipo: el mensaje de la excepción puede traer el texto.
            SinComprension(registro, ex.GetType().Name);
            detectada = new(Intencion.Desconocida, null);
        }

        // R2: MS-03 también responde DESCONOCIDA cuando fallan su modelo o su catálogo; el retiro no depende de él.
        return detectada.Intencion == Intencion.Desconocida && PideRetiro(texto)
            ? new(Intencion.RetirarConsentimiento, null)
            : detectada;
    }

    private async Task RepetirAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        switch (c.UltimoPaso)
        {
            case Pasos.Aviso:
                await PedirConsentimientoAsync(turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.MenuBasico or Pasos.Retirado:
                await MostrarMenuBasicoAsync(turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.ConfirmarLinea:
                var lineas = await LineasAsync(cancelacion).ConfigureAwait(false);
                var linea = lineas.FirstOrDefault(l => l.Codigo == c.LineaPropuesta);
                if (linea is null)
                {
                    await OfrecerLineasAsync(turno, lineas, cancelacion).ConfigureAwait(false);
                }
                else
                {
                    await ConfirmarLineaAsync(turno, linea, cancelacion).ConfigureAwait(false);
                }

                break;
            case Pasos.ElegirLinea:
                await OfrecerLineasAsync(turno, await LineasAsync(cancelacion).ConfigureAwait(false), cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.Derivada:
                await DecirAsync(turno, "Ya avisé a un asesor.", [VolverAlMenu], cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Registrado:
                await DecirAsync(
                        turno,
                        $"Tu solicitud está registrada con el número de seguimiento {c.NumeroSeguimiento}.",
                        null,
                        cancelacion
                    )
                    .ConfigureAwait(false);
                break;
            default:
                await MostrarMenuAsync(turno, cancelacion).ConfigureAwait(false);
                break;
        }
    }

    private async Task PedirConsentimientoAsync(Turno turno, CancellationToken cancelacion)
    {
        var bienvenida = await ObligatoriaAsync(TipoPlantilla.Bienvenida, cancelacion).ConfigureAwait(false);
        var aviso = await ObligatoriaAsync(TipoPlantilla.AvisoPrivacidad, cancelacion).ConfigureAwait(false);
        turno.Conversacion.MostrarAviso(aviso.Version);
        var saludo = await ComponerObligatoriaAsync(bienvenida, cancelacion).ConfigureAwait(false);
        var condiciones = await ComponerObligatoriaAsync(aviso, cancelacion).ConfigureAwait(false);
        await DecirAsync(turno, $"{saludo}\n\n{condiciones}", [Acepto, NoAcepto], cancelacion).ConfigureAwait(false);
    }

    private async Task MostrarMenuAsync(Turno turno, CancellationToken cancelacion)
    {
        var menu = await ObligatoriaAsync(TipoPlantilla.Menu, cancelacion).ConfigureAwait(false);
        turno.Conversacion.GuardarAvance(Pasos.Menu);
        await DecirAsync(
                turno,
                await ComponerObligatoriaAsync(menu, cancelacion).ConfigureAwait(false),
                [.. menu.Opciones.OrderBy(o => o.Orden).Select(o => o.Texto)],
                cancelacion
            )
            .ConfigureAwait(false);
    }

    private async Task MostrarMenuBasicoAsync(Turno turno, CancellationToken cancelacion)
    {
        var menu = await ObligatoriaAsync(TipoPlantilla.MenuBasico, cancelacion).ConfigureAwait(false);
        await DecirAsync(
                turno,
                await ComponerObligatoriaAsync(menu, cancelacion).ConfigureAwait(false),
                [.. menu.Opciones.OrderBy(o => o.Orden).Select(o => o.Texto), Acepto],
                cancelacion
            )
            .ConfigureAwait(false);
    }

    private Task ConfirmarLineaAsync(Turno turno, LineaOferta linea, CancellationToken cancelacion)
    {
        turno.Conversacion.GuardarAvance(Pasos.ConfirmarLinea);
        return DecirAsync(turno, $"¿Te interesa la línea {linea.Nombre}?", [Si, No], cancelacion);
    }

    /// <summary>Vacío si MS-08 falla o no publica ninguna.</summary>
    private async Task<IReadOnlyList<LineaOferta>> LineasAsync(CancellationToken cancelacion)
    {
        try
        {
            return await catalogo.VigentesAsync(cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            SinCatalogo(registro, ex.GetType().Name);
            return [];
        }
    }

    private async Task OfrecerLineasAsync(Turno turno, IReadOnlyList<LineaOferta> lineas, CancellationToken cancelacion)
    {
        if (lineas.Count == 0)
        {
            // El menú vigente incluye al asesor: el prospecto no se queda sin salida.
            await DecirAsync(turno, "Ahora no puedo mostrarte las líneas de crédito.", null, cancelacion)
                .ConfigureAwait(false);
            await MostrarMenuAsync(turno, cancelacion).ConfigureAwait(false);
            return;
        }

        turno.Conversacion.GuardarAvance(Pasos.ElegirLinea);
        await DecirAsync(
                turno,
                "Elige la línea de crédito que te interesa.",
                [.. lineas.Select(l => l.Nombre)],
                cancelacion
            )
            .ConfigureAwait(false);
    }

    private async Task<LineaOferta?> LineaElegidaAsync(Turno turno, CancellationToken cancelacion)
    {
        var lineas = await LineasAsync(cancelacion).ConfigureAwait(false);
        return lineas.FirstOrDefault(l => Es(turno.Eleccion, l.Nombre) || Es(turno.Eleccion, l.Codigo));
    }

    /// <summary>Pasos 30 a 34, 31i y A10.</summary>
    private async Task RegistrarLeadAsync(Turno turno, string linea, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;

        // En la web aún no hay con qué preguntar al core (A10).
        if (c.Canal == TipoCanal.Whatsapp)
        {
            try
            {
                await prospectos.ConsultarSocioAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                // A9: sigue «por verificar».
                SinConsultaSocio(registro, ex.GetType().Name);
            }
        }

        var numero = await leads
            .RegistrarAsync(c.IdProspecto, c.IdConversacion, linea, c.Necesidad!, cancelacion)
            .ConfigureAwait(false);
        c.RegistrarSeguimiento(numero);
        await DecirAsync(turno, $"Registré tu solicitud. Tu número de seguimiento es {numero}.", null, cancelacion)
            .ConfigureAwait(false);
    }

    /// <summary>A6, pasos 25f y 26f. Sigue ACTIVA: DAT-02 exige un asesor para DERIVADA.</summary>
    private async Task DerivarAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        c.GuardarAvance(Pasos.Derivada);
        await publicador
            .PublishAsync(new ConversacionDerivada(c.IdConversacion, c.IdProspecto, c.Canal), cancelacion)
            .ConfigureAwait(false);
        await AvisarAsync(
                RolColaborador.Asesor,
                null,
                $"Un prospecto pide hablar con un asesor. Conversación {c.IdConversacion}.",
                cancelacion
            )
            .ConfigureAwait(false);
        await DecirAsync(turno, "Avisé a un asesor. Te escribirá por este mismo medio.", [VolverAlMenu], cancelacion)
            .ConfigureAwait(false);
    }

    /// <summary>A11, pasos 35k a 38k. El aviso al delegado (38k) lo envía MS-04 al registrar el retiro.</summary>
    private async Task RetirarAsync(Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        await prospectos
            .RegistrarConsentimientoAsync(c.IdProspecto, false, c.VersionAviso!, cancelacion)
            .ConfigureAwait(false);
        c.GuardarAvance(Pasos.Retirado);
        await DecirAsync(
                turno,
                "Registré el retiro de tu consentimiento. Ya no te pediré datos personales.",
                null,
                cancelacion
            )
            .ConfigureAwait(false);
        await MostrarMenuBasicoAsync(turno, cancelacion).ConfigureAwait(false);
    }

    /// <summary><c>null</c> si no hay respuesta publicada o le falta un valor.</summary>
    private async Task<string?> RespuestaFrecuenteAsync(string texto, CancellationToken cancelacion)
    {
        var vigentes = await plantillas.VigentesAsync(cancelacion).ConfigureAwait(false);
        var frecuente = PlantillaMensaje.BuscarRespuesta(
            vigentes.Where(p => p.Tipo == TipoPlantilla.PreguntaFrecuente),
            texto
        );
        if (frecuente is null)
        {
            return null;
        }

        var (respuesta, falta) = await ComponerAsync(frecuente, cancelacion).ConfigureAwait(false);
        if (falta is not null)
        {
            SinParametro(registro, falta);
            return null;
        }

        return respuesta;
    }

    /// <summary>Con los parámetros vigentes; <c>Falta</c> es la primera variable sin valor.</summary>
    private async Task<(string Texto, string? Falta)> ComponerAsync(
        PlantillaMensaje plantilla,
        CancellationToken cancelacion
    )
    {
        var variables = PlantillaMensaje.VariablesDe(plantilla.Texto);
        if (variables.Count == 0)
        {
            return (plantilla.Texto, null);
        }

        var datos = (await parametros.VigentesAsync(cancelacion).ConfigureAwait(false)).ToDictionary(
            p => p.Clave,
            p => p.Valor
        );
        return (plantilla.Componer(datos), variables.FirstOrDefault(v => !datos.ContainsKey(v)));
    }

    /// <summary>Nunca se envía una variable sin valor.</summary>
    private async Task<string> ComponerObligatoriaAsync(PlantillaMensaje plantilla, CancellationToken cancelacion)
    {
        var (texto, falta) = await ComponerAsync(plantilla, cancelacion).ConfigureAwait(false);
        return falta is null ? texto : throw new InvalidOperationException($"Falta publicar el parámetro {falta}.");
    }

    /// <summary>El texto del aviso y los menús los publica el Administrador: July no los inventa.</summary>
    private async Task<PlantillaMensaje> ObligatoriaAsync(TipoPlantilla tipo, CancellationToken cancelacion) =>
        await plantillas.VigenteAsync(tipo, cancelacion).ConfigureAwait(false)
        ?? throw new InvalidOperationException($"Falta publicar la plantilla {ValorCls.De(tipo)}.");

    private Task DecirAsync(
        Turno turno,
        string texto,
        IReadOnlyList<string>? opciones,
        CancellationToken cancelacion
    ) => salida.DecirAsync(turno.Conversacion, turno.Destino, texto, opciones, cancelacion);

    private Task AvisarAsync(RolColaborador? rol, Guid? colaborador, string contenido, CancellationToken cancelacion) =>
        publicador.PublishAsync(
            new EnviarAviso
            {
                RolDestino = rol,
                IdColaboradorDestino = colaborador,
                Contenido = contenido,
            },
            cancelacion
        );

    private sealed record Turno(
        Conversacion Conversacion,
        Destino Destino,
        TipoMensaje Tipo,
        string Texto,
        string Eleccion
    );
}
