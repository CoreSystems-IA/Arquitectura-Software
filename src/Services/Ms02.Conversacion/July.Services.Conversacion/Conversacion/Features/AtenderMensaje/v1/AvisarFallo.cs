using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features.CompletarRetiro.V1;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>El mensaje no se pudo atender y va a fallidos. Devuelve <c>false</c> si no hay que responder.</summary>
public sealed record AvisarFalloComando(MensajeRecibido Mensaje) : ICommand<bool>;

/// <summary>
/// Pide al prospecto que repita, sin cambiar el paso ni el estado y sin registrar su mensaje, para que al repetirlo
/// (o reprocesarlo desde fallidos) se atienda donde estaba. El retiro del consentimiento no depende de que lo repita:
/// se anota para registrarlo después (R2). No guarda: lo hace el consumidor.
/// </summary>
public sealed class AvisarFalloManejador(
    IConversacionRepositorio conversaciones,
    IProspectos prospectos,
    Salida salida,
    IEventPublisher publicador,
    CifradorColumna cifrador,
    IComprension comprension
) : ICommandHandler<AvisarFalloComando, bool>
{
    private const string TextoRetiro =
        "Recibí el retiro de tu consentimiento. Ya no te pediré datos personales. "
        + "Te confirmaré cuando quede registrado.";

    private const string Texto = "No pude completar tu pedido. Escríbeme de nuevo tu último mensaje en unos minutos.";

    public async Task<Result<bool>> HandleAsync(AvisarFalloComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var entrada = comando.Mensaje;
        if (await conversaciones.ExisteMensajeAsync(entrada.IdExterno, cancelacion).ConfigureAwait(false))
        {
            return false;
        }

        var conversacion = await BuscarAsync(entrada, cancelacion).ConfigureAwait(false);
        var retiro = await AnotarRetiroAsync(entrada, conversacion, cancelacion).ConfigureAwait(false);
        // En DERIVADA contesta el asesor, salvo el retiro o que July espere respuesta sobre la cita.
        if (!retiro && conversacion is { Estado: EstadoConversacion.Derivada, PasoCita: null })
        {
            return false;
        }

        var texto = retiro ? TextoRetiro : Texto;
        var destino = new Destino(entrada.TelefonoCifrado, entrada.HuellaSesion);
        var id = AtenderMensajeManejador.IdDeterminista($"sin-atender:{entrada.IdExterno}");
        if (conversacion is null)
        {
            // Sin conversación (o sin saber cuál es) se responde sin crearla: aún no hay consentimiento.
            await publicador
                .PublishAsync(
                    new EnviarMensaje(
                        id,
                        AtenderMensajeManejador.IdDeterminista($"sin-conversacion:{entrada.IdExterno}"),
                        entrada.Canal,
                        destino.TelefonoCifrado,
                        destino.HuellaSesion,
                        TipoMensaje.Texto,
                        texto,
                        [],
                        []
                    ),
                    cancelacion
                )
                .ConfigureAwait(false);
            return true;
        }

        // Las mismas opciones: siguen siendo las últimas ofrecidas y repetir la elección funciona.
        var opciones = retiro
            ? []
            : await conversaciones
                .OpcionesOfrecidasAsync(conversacion.IdConversacion, cancelacion)
                .ConfigureAwait(false);
        await salida
            .DecirAsync(conversacion, destino, texto, opciones, cancelacion, idMensaje: id)
            .ConfigureAwait(false);
        return true;
    }

    private async Task<bool> AnotarRetiroAsync(
        MensajeRecibido entrada,
        Conversacion? conversacion,
        CancellationToken cancelacion
    )
    {
        // En la web sin conversación no hay consentimiento que retirar.
        if (entrada.Tipo != TipoMensaje.Texto || (conversacion is null && entrada.Canal == TipoCanal.Web))
        {
            return false;
        }

        if (!await PideRetiroAsync(entrada, conversacion, cancelacion).ConfigureAwait(false))
        {
            return false;
        }

        var clave = Retiro.Clave(entrada, cifrador);
        if (await conversaciones.BuscarRetiroAsync(clave, cancelacion).ConfigureAwait(false) is null)
        {
            conversaciones.Agregar(
                RetiroPendiente.Anotar(clave, entrada.Canal, entrada.TelefonoCifrado, entrada.FechaHora)
            );
        }

        // Desde ya no se le piden datos.
        conversacion?.GuardarAvance(Pasos.Retirado);
        conversacion?.CerrarCita();
        return true;
    }

    private async Task<bool> PideRetiroAsync(
        MensajeRecibido entrada,
        Conversacion? conversacion,
        CancellationToken cancelacion
    )
    {
        if (conversacion is { UltimoPaso: Pasos.Aviso or Pasos.MenuBasico })
        {
            return false;
        }

        var texto = DatosCifrados.Revelar(entrada, cifrador).Contenido;
        var evidente = AtenderMensajeManejador.SinMs03(texto).Intencion == Intencion.RetirarConsentimiento;

        // Ya retirado: solo si sigue pendiente, para contestar lo mismo a quien lo repite.
        if (conversacion is { UltimoPaso: Pasos.Retirado })
        {
            return evidente
                && await conversaciones
                    .BuscarRetiroAsync(Retiro.Clave(entrada, cifrador), cancelacion)
                    .ConfigureAwait(false)
                    is not null;
        }

        if (evidente)
        {
            return true;
        }

        // A MS-03 solo donde ya se le preguntaba: ni datos sensibles ni una opción ofrecida.
        if (conversacion is null || FlujoDos.EsSensible(conversacion.UltimoPaso))
        {
            return false;
        }

        var eleccion = entrada.Opciones.Count > 0 ? entrada.Opciones[0] : texto;
        var ofrecidas = await conversaciones
            .OpcionesOfrecidasAsync(conversacion.IdConversacion, cancelacion)
            .ConfigureAwait(false);
        if (ofrecidas.Any(o => AtenderMensajeManejador.Es(eleccion, o)))
        {
            return false;
        }

        try
        {
            var detectada = await comprension
                .DetectarAsync(conversacion.IdConversacion, Mensaje.Enmascarar(texto), cancelacion)
                .ConfigureAwait(false);
            return detectada.Intencion == Intencion.RetirarConsentimiento;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary><c>null</c> si no hay conversación abierta o MS-04 no dice de quién es el teléfono.</summary>
    private async Task<Conversacion?> BuscarAsync(MensajeRecibido entrada, CancellationToken cancelacion)
    {
        // En la web la sesión fija el identificador del prospecto: no hace falta MS-04.
        var prospecto = AtenderMensajeManejador.IdDeterminista($"web:{entrada.HuellaSesion}");
        if (entrada.Canal != TipoCanal.Web)
        {
            try
            {
                var telefono = cifrador.Descifrar(Convert.FromBase64String(entrada.TelefonoCifrado!));
                prospecto = (
                    await prospectos
                        .CrearAsync(
                            AtenderMensajeManejador.IdDeterminista($"mensaje:{entrada.IdMensaje}"),
                            entrada.Canal,
                            telefono,
                            cancelacion
                        )
                        .ConfigureAwait(false)
                ).IdProspecto;
            }
            catch (Exception) when (!cancelacion.IsCancellationRequested)
            {
                return null;
            }
        }

        return await conversaciones.BuscarAbiertaAsync(prospecto, entrada.Canal, cancelacion).ConfigureAwait(false);
    }
}
