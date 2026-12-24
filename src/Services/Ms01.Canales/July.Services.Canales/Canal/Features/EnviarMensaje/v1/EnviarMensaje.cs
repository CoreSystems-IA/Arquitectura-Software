using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Canales.Contracts;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Canales.Features.EnviarMensaje.V1;

public sealed record EnviarMensajeComando(July.Services.Shared.Canales.EnviarMensaje Mensaje) : ICommand<bool>;

/// <summary>CU-08 flujo 1, pasos 11 y 12. No guarda: lo hace el consumidor.</summary>
public sealed class EnviarMensajeManejador(
    ICanalWhatsapp whatsapp,
    ISalidaWeb web,
    CifradorColumna cifrador,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<EnviarMensajeComando, bool>
{
    private static readonly Error SinDestinatario = Error.Validacion(
        "MS01.SIN_DESTINATARIO",
        "El mensaje no tiene destinatario para su canal."
    );

    public async Task<Result<bool>> HandleAsync(EnviarMensajeComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var mensaje = comando.Mensaje;
        var salida = new MensajeSalida(
            mensaje.IdMensaje,
            mensaje.Tipo,
            mensaje.Contenido,
            mensaje.Opciones ?? [],
            mensaje.Adjuntos ?? []
        );
        switch (mensaje.Canal)
        {
            case TipoCanal.Whatsapp when !string.IsNullOrEmpty(mensaje.TelefonoCifrado):
                var telefono = cifrador.Descifrar(Convert.FromBase64String(mensaje.TelefonoCifrado));
                await whatsapp.EnviarAsync(telefono, salida, cancelacion).ConfigureAwait(false);
                break;
            case TipoCanal.Web when !string.IsNullOrEmpty(mensaje.HuellaSesion):
                await web.DejarAsync(mensaje.HuellaSesion, salida, cancelacion).ConfigureAwait(false);
                break;
            default:
                return SinDestinatario;
        }

        await publicador
            .PublishAsync(
                new MensajeEntregado(mensaje.IdMensaje, mensaje.IdConversacion, mensaje.Canal, reloj.GetUtcNow()),
                cancelacion
            )
            .ConfigureAwait(false);
        return true;
    }
}
