using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>El mensaje no se pudo atender y va a fallidos. Devuelve <c>false</c> si no hay que responder.</summary>
public sealed record AvisarFalloComando(MensajeRecibido Mensaje) : ICommand<bool>;

/// <summary>
/// Pide al prospecto que repita, sin cambiar el paso ni el estado y sin registrar su mensaje, para que al repetirlo
/// (o reprocesarlo desde fallidos) se atienda donde estaba. No guarda: lo hace el consumidor.
/// </summary>
public sealed class AvisarFalloManejador(
    IConversacionRepositorio conversaciones,
    IProspectos prospectos,
    Salida salida,
    IEventPublisher publicador,
    CifradorColumna cifrador
) : ICommandHandler<AvisarFalloComando, bool>
{
    // Sirve también para el retiro del consentimiento: no da nada por registrado.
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
        // En DERIVADA contesta el asesor, salvo que July espere respuesta sobre la cita.
        if (conversacion is { Estado: EstadoConversacion.Derivada, PasoCita: null })
        {
            return false;
        }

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
                        Texto,
                        [],
                        []
                    ),
                    cancelacion
                )
                .ConfigureAwait(false);
            return true;
        }

        // Las mismas opciones: siguen siendo las últimas ofrecidas y repetir la elección funciona.
        var opciones = await conversaciones
            .OpcionesOfrecidasAsync(conversacion.IdConversacion, cancelacion)
            .ConfigureAwait(false);
        await salida
            .DecirAsync(conversacion, destino, Texto, opciones, cancelacion, idMensaje: id)
            .ConfigureAwait(false);
        return true;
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
