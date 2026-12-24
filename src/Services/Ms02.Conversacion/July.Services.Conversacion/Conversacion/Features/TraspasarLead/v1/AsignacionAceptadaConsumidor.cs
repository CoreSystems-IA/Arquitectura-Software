using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Asignacion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Conversaciones.Features.TraspasarLead.V1;

/// <summary>Adapta el evento de MS-12.</summary>
public sealed class AsignacionAceptadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<AsignacionAceptadaConsumidor<TContexto>> registro
) : IdempotentConsumer<AsignacionAceptada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => AsignacionAceptada.Clave;

    protected override async Task ProcesarAsync(
        AsignacionAceptada evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(evento);
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<TraspasarLeadComando, bool>>()
            .HandleAsync(new(evento.IdConversacion, evento.IdAsesor), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
