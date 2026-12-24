using July.BuildingBlocks.Core.Messaging;

namespace July.BuildingBlocks.Persistence.Oracle;

/// <summary>Publica escribiendo en el outbox del servicio: el evento sale cuando se guarda el cambio que lo produjo.</summary>
public sealed class PublicadorOutbox<TContexto>(TContexto contexto) : IEventPublisher
    where TContexto : JulyDbContext
{
    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        contexto.AgregarAlOutbox(evento);
        return Task.CompletedTask;
    }
}
