using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Conversaciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Catalogo.Features.AplicarTasa.V1;

/// <summary>Adapta el evento de MS-02. Genérico para que Features no dependa del DbContext del servicio.</summary>
public sealed class ValorPublicadoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<ValorPublicadoConsumidor<TContexto>> registro
) : IdempotentConsumer<ValorPublicado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms02.valor-publicado";

    protected override async Task ProcesarAsync(
        ValorPublicado evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(evento);
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<AplicarTasaComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
