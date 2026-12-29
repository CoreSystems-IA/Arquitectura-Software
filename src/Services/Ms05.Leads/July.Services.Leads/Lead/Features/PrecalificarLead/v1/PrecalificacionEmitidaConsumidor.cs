using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Precalificacion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Leads.Features.PrecalificarLead.V1;

/// <summary>Adapta el evento de MS-09. Genérico para que Features no dependa del DbContext del servicio.</summary>
public sealed class PrecalificacionEmitidaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<PrecalificacionEmitidaConsumidor<TContexto>> registro
) : IdempotentConsumer<PrecalificacionEmitida, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => PrecalificacionEmitida.Clave;

    protected override async Task ProcesarAsync(
        PrecalificacionEmitida evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(evento);
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<PrecalificarLeadComando, bool>>()
            .HandleAsync(new(evento.IdLead, evento.Resultado, evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
