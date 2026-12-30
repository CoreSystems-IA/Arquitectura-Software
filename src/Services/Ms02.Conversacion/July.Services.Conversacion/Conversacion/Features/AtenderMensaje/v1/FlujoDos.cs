using System.Globalization;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Logging;
using Turno = July.Services.Conversaciones.Features.AtenderMensaje.V1.AtenderMensajeManejador.Turno;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>
/// CU-08 flujo 2, pasos 1 a 36 (A1 a A4); reparte el resto a <see cref="FlujoDosSimulacion"/> y <see cref="FlujoDosCierre"/>. <c>ultimo_paso</c> es el paso en el que July espera; el estado del
/// crédito es de MS-06 y aquí no se copia. No guarda: lo hace el consumidor.
/// </summary>
public sealed partial class FlujoDos(
    ISolicitudes solicitudes,
    IProspectos prospectos,
    ILeads leads,
    ICatalogoLineas catalogo,
    FlujoDosSimulacion simulacion,
    FlujoDosCierre cierre,
    ILogger<FlujoDos> registro
)
{
    private const int LargoValor = 1000; // El máximo de MS-06.
    private const string Simular = "Simular mi crédito";
    private const string SonCorrectos = "Sí, son correctos";
    private const string TodoCorrecto = "Todo está correcto";
    private const string Corregir = "Corregir un dato";

    private static readonly (CampoSolicitud Campo, string Nombre)[] Corregibles =
    [
        (CampoSolicitud.Monto, "Monto"),
        (CampoSolicitud.Plazo, "Plazo"),
        (CampoSolicitud.Destino, "Destino"),
        (CampoSolicitud.Nombres, "Nombres"),
        (CampoSolicitud.Cedula, "Cédula"),
        (CampoSolicitud.Correo, "Correo"),
        (CampoSolicitud.Telefono, "Teléfono"),
        (CampoSolicitud.IngresosMensuales, "Ingresos"),
        (CampoSolicitud.ActividadEconomica, "Actividad"),
    ];

    internal static Guid IdSolicitud(Conversacion c) =>
        AtenderMensajeManejador.IdDeterminista($"solicitud:{c.IdConversacion}");

    /// <summary>Donde se esperan identidad, ingresos o actividad (también al corregir), el texto no sale de MS-02.</summary>
    internal static bool EsSensible(string paso) =>
        paso is Pasos.Identidad or Pasos.Ingresos or Pasos.DatosSocio or Pasos.Resumen or Pasos.Correccion;

    /// <summary>Pasos 1 a 5. También retoma: sigue donde esté la solicitud.</summary>
    internal async Task IniciarAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var lead = await leads
            .RegistrarAsync(c.IdProspecto, c.IdConversacion, c.LineaPropuesta!, c.Necesidad!, cancelacion)
            .ConfigureAwait(false);
        var iniciada = await solicitudes
            .IniciarAsync(IdSolicitud(c), lead.IdLead, c.IdProspecto, c.LineaPropuesta!, cancelacion)
            .ConfigureAwait(false);
        if (iniciada.Rechazo is { } rechazo)
        {
            if (rechazo.Codigo != "MS06.LINEA_NO_VIGENTE")
            {
                throw new InvalidOperationException($"MS-06 no inició la solicitud: {rechazo.Codigo}.");
            }

            // A8: la elegida salió de vigencia antes de empezar.
            await july.DecirAsync(turno, "La línea que elegiste ya no está vigente.", null, cancelacion)
                .ConfigureAwait(false);
            await simulacion.OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        await leads.IniciarCapturaAsync(lead.IdLead, cancelacion).ConfigureAwait(false);
        if (iniciada.Valor!.Estado != EstadoSolicitud.EnCaptura)
        {
            if (!await cierre.RecordarCitaAsync(july, turno, lead.IdLead, cancelacion).ConfigureAwait(false))
            {
                await InformarConfirmadaAsync(july, turno, cancelacion).ConfigureAwait(false);
            }

            return;
        }

        var pendiente = await solicitudes.CampoPendienteAsync(IdSolicitud(c), cancelacion).ConfigureAwait(false);
        await SeguirAsync(july, turno, pendiente, cancelacion).ConfigureAwait(false);
    }

    internal async Task AtenderAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;

        var detectada =
            EsSensible(c.UltimoPaso) || await july.EsOfrecidaAsync(turno, cancelacion).ConfigureAwait(false)
                ? AtenderMensajeManejador.SinMs03(turno.Texto)
                : await july.DetectarAsync(c, turno.Texto, cancelacion).ConfigureAwait(false);
        switch (detectada.Intencion)
        {
            case Intencion.RetirarConsentimiento:
                await july.RetirarAsync(turno, cancelacion).ConfigureAwait(false);
                return;
            case Intencion.HablarConAsesor:
                await july.DerivarAsync(turno, cancelacion).ConfigureAwait(false);
                return;
        }

        if (
            turno.Texto.Contains('?', StringComparison.Ordinal)
            && await july.RespuestaFrecuenteAsync(turno.Texto, cancelacion).ConfigureAwait(false) is { } respuesta
        )
        {
            await july.DecirAsync(turno, respuesta, null, cancelacion).ConfigureAwait(false);
            await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        var corregir =
            AtenderMensajeManejador.Es(turno.Eleccion, Corregir)
            || AtenderMensajeManejador.Es(turno.Eleccion, "corregir");
        var si = AtenderMensajeManejador.Es(turno.Eleccion, "sí") || AtenderMensajeManejador.Es(turno.Eleccion, "si");
        switch (c.UltimoPaso)
        {
            case Pasos.Condiciones:
                await RegistrarCondicionesAsync(july, turno, detectada, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Identidad:
                await RegistrarIdentidadAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Ingresos:
                await RegistrarAsync(july, turno, [Dato(c.CampoPorCorregir!.Value, turno.Texto)], cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.Correccion when c.CampoPorCorregir is null:
                await ElegirCampoAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Correccion when c.CampoPorCorregir <= CampoSolicitud.Destino:
            case Pasos.Correccion when c.CampoPorCorregir >= CampoSolicitud.IngresosMensuales:
                await RegistrarAsync(july, turno, [Dato(c.CampoPorCorregir!.Value, turno.Texto)], cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.Correccion:
                await RegistrarIdentidadAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.DatosSocio when si || AtenderMensajeManejador.Es(turno.Eleccion, SonCorrectos):
                var pendiente = await solicitudes
                    .CampoPendienteAsync(IdSolicitud(c), cancelacion)
                    .ConfigureAwait(false);
                await SeguirAsync(july, turno, pendiente, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.DatosSocio when corregir:
                // A1: del socio solo se mostraron los datos de identidad.
                await OfrecerCamposAsync(
                        july,
                        turno,
                        Corregibles.Where(x => x.Campo is >= CampoSolicitud.Nombres and <= CampoSolicitud.Telefono),
                        cancelacion
                    )
                    .ConfigureAwait(false);
                break;
            case Pasos.Resumen when si || AtenderMensajeManejador.Es(turno.Eleccion, TodoCorrecto):
                await solicitudes.ConfirmarAsync(IdSolicitud(c), cancelacion).ConfigureAwait(false);
                await InformarConfirmadaAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Resumen when corregir:
                await OfrecerCamposAsync(july, turno, Corregibles, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Confirmada when si || AtenderMensajeManejador.Es(turno.Eleccion, Simular):
                await simulacion.SimularAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Elegida when AtenderMensajeManejador.Es(turno.Eleccion, FlujoDosSimulacion.Precalificar):
                await cierre.PrecalificarAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case var paso when FlujoDosSimulacion.Atiende(paso):
                // Sin solicitud todavía (A8 al iniciar): con la línea ya elegida, se inicia.
                if (await simulacion.AtenderAsync(july, turno, detectada, cancelacion).ConfigureAwait(false))
                {
                    await IniciarAsync(july, turno, cancelacion).ConfigureAwait(false);
                }

                break;
            case var paso when FlujoDosCierre.Atiende(paso):
                await cierre.AtenderAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            default:
                await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
        }
    }

    /// <summary>Vuelve a preguntar lo del paso en curso.</summary>
    internal async Task RepetirAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        switch (c.UltimoPaso)
        {
            case Pasos.DatosSocio:
                var socio = await prospectos.ObtenerAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
                await MostrarDatosAsync(july, turno, socio, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Resumen:
                await ResumirAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Correccion when c.CampoPorCorregir is { } campo:
                await PedirValorAsync(july, turno, campo, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Correccion:
                await OfrecerCamposAsync(july, turno, Corregibles, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Confirmada:
                await InformarConfirmadaAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case var paso when FlujoDosSimulacion.Atiende(paso):
                await simulacion.RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case var paso when FlujoDosCierre.Atiende(paso):
                await cierre.RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            default:
                await PreguntarAsync(july, turno, c.CampoPorCorregir!.Value, cancelacion).ConfigureAwait(false);
                break;
        }
    }

    /// <summary>
    /// El texto libre va a MS-06 sin cédulas, teléfonos ni correos; el resto, tal cual para que lo valide.
    /// </summary>
    private static DatoSolicitud Dato(CampoSolicitud campo, string valor)
    {
        if (campo is CampoSolicitud.Destino or CampoSolicitud.ActividadEconomica)
        {
            valor = Mensaje.Enmascarar(valor);
        }

        return new(campo, valor.Length <= LargoValor ? valor : valor[..LargoValor]);
    }

    private static string Nombre(CampoSolicitud campo) => Corregibles.Single(x => x.Campo == campo).Nombre;

    [LoggerMessage(Level = LogLevel.Warning, Message = "MS-08 no respondió la línea ({Tipo}).")]
    private static partial void SinLinea(ILogger registro, string tipo);

    /// <summary>Paso 14a.</summary>
    private static Task MostrarDatosAsync(
        AtenderMensajeManejador july,
        Turno turno,
        ProspectoRespuesta socio,
        CancellationToken cancelacion
    )
    {
        turno.Conversacion.GuardarAvance(Pasos.DatosSocio);
        var datos = Mensaje.Enmascarar(
            $"Nombres: {socio.Nombres}\nCédula: {socio.Cedula}\nCorreo: {socio.Correo}\nTeléfono: {socio.Telefono}"
        );
        return july.DecirAsync(
            turno,
            $"Tengo estos datos tuyos. ¿Siguen vigentes?\n{datos}",
            [SonCorrectos, Corregir],
            cancelacion
        );
    }

    /// <summary>Paso 36.</summary>
    private static Task InformarConfirmadaAsync(
        AtenderMensajeManejador july,
        Turno turno,
        CancellationToken cancelacion
    )
    {
        turno.Conversacion.GuardarAvance(Pasos.Confirmada);
        return july.DecirAsync(
            turno,
            "Tu solicitud quedó confirmada. Ahora veamos cuánto pagarías.",
            [Simular],
            cancelacion
        );
    }

    private static Task OfrecerCamposAsync(
        AtenderMensajeManejador july,
        Turno turno,
        IEnumerable<(CampoSolicitud Campo, string Nombre)> campos,
        CancellationToken cancelacion
    )
    {
        turno.Conversacion.GuardarAvance(Pasos.Correccion);
        return july.DecirAsync(turno, "¿Qué dato quieres corregir?", [.. campos.Select(x => x.Nombre)], cancelacion);
    }

    private static Task PedirValorAsync(
        AtenderMensajeManejador july,
        Turno turno,
        CampoSolicitud campo,
        CancellationToken cancelacion
    ) =>
        july.DecirAsync(
            turno,
            $"Escribe el nuevo valor de: {Nombre(campo).ToLower(CultureInfo.InvariantCulture)}.",
            null,
            cancelacion
        );

    /// <summary>Paso 8: lo que MS-03 reconoció y, si no trae el pedido, el texto tal cual.</summary>
    private async Task RegistrarCondicionesAsync(
        AtenderMensajeManejador july,
        Turno turno,
        IntencionRespuesta detectada,
        CancellationToken cancelacion
    )
    {
        var pedido = turno.Conversacion.CampoPorCorregir!.Value;
        var datos = new List<DatoSolicitud>();

        // Un número suelto al pedir el plazo no puede pisar el monto.
        if (detectada.Monto is { } monto && (pedido != CampoSolicitud.Plazo || detectada.Plazo is not null))
        {
            datos.Add(new(CampoSolicitud.Monto, monto.ToString("0.##", CultureInfo.InvariantCulture)));
        }

        if (detectada.Plazo is { } plazo)
        {
            datos.Add(new(CampoSolicitud.Plazo, plazo.ToString(CultureInfo.InvariantCulture)));
        }

        if (detectada.Destino is { } destino)
        {
            datos.Add(Dato(CampoSolicitud.Destino, destino));
        }

        if (!datos.Exists(d => d.Campo == pedido))
        {
            datos.Add(Dato(pedido, turno.Texto));
        }

        await RegistrarAsync(july, turno, datos, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Datos que guarda MS-06 (pasos 8, 26 y 32d; A2: 17b y 18b).</summary>
    private async Task RegistrarAsync(
        AtenderMensajeManejador july,
        Turno turno,
        IReadOnlyList<DatoSolicitud> datos,
        CancellationToken cancelacion
    )
    {
        var c = turno.Conversacion;
        var registro = await solicitudes.RegistrarAsync(IdSolicitud(c), datos, cancelacion).ConfigureAwait(false);
        foreach (var error in registro.Errores)
        {
            await july.DecirAsync(turno, error.Motivo, null, cancelacion).ConfigureAwait(false);
        }

        if (c.UltimoPaso == Pasos.Correccion && registro.Errores.Count > 0)
        {
            await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        // A1: al completar monto, plazo y destino. Solo WhatsApp: en la web nadie ha probado quién es.
        if (
            c.UltimoPaso == Pasos.Condiciones
            && c.Canal == TipoCanal.Whatsapp
            && registro.CampoPendiente is null or >= CampoSolicitud.IngresosMensuales
        )
        {
            var socio = await prospectos.ObtenerAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
            if (
                socio is { CondicionSocio: CondicionSocio.Socio, Nombres: not null, Cedula: not null }
                && socio is { Correo: not null, Telefono: not null }
            )
            {
                await MostrarDatosAsync(july, turno, socio, cancelacion).ConfigureAwait(false);
                return;
            }
        }

        await SeguirAsync(july, turno, registro.CampoPendiente, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 16 a 19 y A3: la identidad es de MS-04.</summary>
    private async Task RegistrarIdentidadAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var campo = c.CampoPorCorregir!.Value;
        var valor = turno.Texto.Trim();
        if (campo is CampoSolicitud.Cedula or CampoSolicitud.Telefono)
        {
            valor = string.Concat(valor.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries));
        }

        var rechazo = await prospectos
            .RegistrarIdentidadAsync(c.IdProspecto, campo, valor, cancelacion)
            .ConfigureAwait(false);
        if (rechazo is null)
        {
            var pendiente = await solicitudes.CampoPendienteAsync(IdSolicitud(c), cancelacion).ConfigureAwait(false);
            await SeguirAsync(july, turno, pendiente, cancelacion).ConfigureAwait(false);
            return;
        }

        if (rechazo.Codigo == "MS04.CORE_NO_DISPONIBLE")
        {
            await july.DecirAsync(
                    turno,
                    "Ahora no puedo validar ese dato. Intenta en unos minutos, por favor.",
                    null,
                    cancelacion
                )
                .ConfigureAwait(false);
            return;
        }

        var motivo = rechazo.Codigo is "MS04.CEDULA_NO_VALIDA" or "MS04.TELEFONO_DEL_CANAL"
            ? rechazo.Texto
            : campo switch
            {
                CampoSolicitud.Cedula => "La cédula tiene 10 dígitos.",
                CampoSolicitud.Telefono => "Escribe un celular de 10 dígitos que empiece con 09.",
                CampoSolicitud.Correo => "Ese correo no parece válido; por ejemplo, nombre@correo.com.",
                _ => "Escribe tus nombres y apellidos, hasta 150 caracteres.",
            };
        await july.DecirAsync(turno, motivo, null, cancelacion).ConfigureAwait(false);
        await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
    }

    private Task SeguirAsync(
        AtenderMensajeManejador july,
        Turno turno,
        CampoSolicitud? pendiente,
        CancellationToken cancelacion
    ) =>
        pendiente is { } campo
            ? PreguntarAsync(july, turno, campo, cancelacion)
            : ResumirAsync(july, turno, cancelacion);

    /// <summary>Pasos 6, 14 y 24: un dato por mensaje.</summary>
    private async Task PreguntarAsync(
        AtenderMensajeManejador july,
        Turno turno,
        CampoSolicitud campo,
        CancellationToken cancelacion
    )
    {
        var c = turno.Conversacion;
        var paso = campo switch
        {
            <= CampoSolicitud.Destino => Pasos.Condiciones,
            <= CampoSolicitud.Telefono => Pasos.Identidad,
            _ => Pasos.Ingresos,
        };
        c.Esperar(paso, campo);

        LineaCondiciones? linea = null;
        if (campo is CampoSolicitud.Monto or CampoSolicitud.Plazo)
        {
            try
            {
                linea = await catalogo.ObtenerAsync(c.LineaPropuesta!, cancelacion).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                // Se pregunta igual, sin los límites.
                SinLinea(registro, ex.GetType().Name);
            }
        }

        var rango = string.Empty;
        if (linea is not null)
        {
            rango = string.Create(
                CultureInfo.InvariantCulture,
                $" Va de {linea.MontoMinimo:0.##} a {linea.MontoMaximo:0.##} dólares."
            );
        }

        var texto = campo switch
        {
            CampoSolicitud.Monto =>
                $"¿Cuánto necesitas?{rango}\n\nPuedes decírmelo todo junto, por ejemplo: «5000 a 24 meses para mercadería».",
            CampoSolicitud.Plazo => "¿A qué plazo quieres pagarlo?",
            CampoSolicitud.Destino => "¿Para qué usarás el crédito?",
            CampoSolicitud.Nombres => "Ahora tus datos. ¿Cuáles son tus nombres y apellidos?",
            CampoSolicitud.Cedula => "¿Cuál es tu número de cédula?",
            CampoSolicitud.Correo => "¿Cuál es tu correo electrónico?",
            CampoSolicitud.Telefono => "¿A qué teléfono celular podemos llamarte?",
            CampoSolicitud.IngresosMensuales => "¿Cuánto ganas al mes, aproximadamente?",
            _ => "¿A qué te dedicas?",
        };
        IReadOnlyList<string>? opciones =
            campo == CampoSolicitud.Plazo && linea is not null
                ? [.. linea.Plazos.Take(10).Select(p => $"{p} meses")]
                : null;
        await july.DecirAsync(turno, texto, opciones, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 28 a 30.</summary>
    private async Task ResumirAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var resumen = await solicitudes.ResumenAsync(IdSolicitud(c), cancelacion).ConfigureAwait(false);
        c.GuardarAvance(Pasos.Resumen);
        await july.DecirAsync(
                turno,
                $"Revisa que todo esté bien:\n{Mensaje.Enmascarar(resumen)}",
                [TodoCorrecto, Corregir],
                cancelacion
            )
            .ConfigureAwait(false);
    }

    private Task ElegirCampoAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        foreach (var (campo, nombre) in Corregibles)
        {
            if (AtenderMensajeManejador.Es(turno.Eleccion, nombre))
            {
                turno.Conversacion.Esperar(Pasos.Correccion, campo);
                return PedirValorAsync(july, turno, campo, cancelacion);
            }
        }

        return RepetirAsync(july, turno, cancelacion);
    }
}
