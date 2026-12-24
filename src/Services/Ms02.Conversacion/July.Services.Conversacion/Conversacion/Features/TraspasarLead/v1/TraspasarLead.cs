using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Conversaciones.Features.TraspasarLead.V1;

/// <summary>Devuelve <c>false</c> si no hubo nada que traspasar.</summary>
public sealed record TraspasarLeadComando(Guid IdConversacion, Guid IdAsesor) : ICommand<bool>;

/// <summary>CU-08 flujo 3, pasos 21 a 24. No guarda: lo hace el consumidor.</summary>
public sealed class TraspasarLeadManejador(
    IConversacionRepositorio conversaciones,
    Salida salida,
    IEventPublisher publicador
) : ICommandHandler<TraspasarLeadComando, bool>
{
    public async Task<Result<bool>> HandleAsync(TraspasarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var conversacion = await conversaciones.ObtenerAsync(comando.IdConversacion, cancelacion).ConfigureAwait(false);
        if (conversacion is null)
        {
            return Errores.NoEncontrada;
        }

        if (conversacion.Estado == EstadoConversacion.Cerrada || conversacion.IdAsesorAsignado == comando.IdAsesor)
        {
            return false;
        }

        var destino = await salida.DestinoAsync(conversacion, cancelacion).ConfigureAwait(false);
        conversacion.Traspasar(comando.IdAsesor);
        await salida
            .DecirAsync(
                conversacion,
                destino,
                "A partir de ahora te atiende un asesor comercial por este mismo medio.",
                null,
                cancelacion
            )
            .ConfigureAwait(false);
        await publicador
            .PublishAsync(
                new EnviarAviso
                {
                    IdColaboradorDestino = comando.IdAsesor,
                    Contenido = $"Tienes la conversación {conversacion.IdConversacion} con su historial.",
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return true;
    }
}
