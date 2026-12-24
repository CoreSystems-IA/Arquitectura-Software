using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Features.EnviarMensaje.V1;

/// <summary>Adapta el comando de MS-02. Genérico para que Features no dependa del DbContext del servicio.</summary>
public sealed class EnviarMensajeConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<EnviarMensajeConsumidor<TContexto>> registro
) : IdempotentConsumer<July.Services.Shared.Canales.EnviarMensaje, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => July.Services.Shared.Canales.EnviarMensaje.Clave;

    protected override async Task ProcesarAsync(
        July.Services.Shared.Canales.EnviarMensaje evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<EnviarMensajeComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
