using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client.Events;

namespace July.Services.Auditoria.Features.RegistrarEvento.V1;

/// <summary>Una sola cola con todo lo que pasa por el exchange (C1).</summary>
public sealed class AuditoriaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<AuditoriaConsumidor<TContexto>> registro
) : IdempotentConsumer<EventoAuditado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "#";

    protected override EventoAuditado Leer(BasicDeliverEventArgs entrega)
    {
        ArgumentNullException.ThrowIfNull(entrega);
        return Traduccion.Traducir(entrega.RoutingKey, entrega.Body.Span);
    }

    protected override Task ProcesarAsync(
        EventoAuditado evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    ) =>
        servicios
            .GetRequiredService<ICommandHandler<RegistrarEventoComando, bool>>()
            .HandleAsync(new(evento), cancelacion);
}
