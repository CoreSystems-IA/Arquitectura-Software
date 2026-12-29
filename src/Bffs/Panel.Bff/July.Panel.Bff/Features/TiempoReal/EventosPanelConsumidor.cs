using July.BuildingBlocks.Messaging.RabbitMQ;
using Microsoft.Extensions.Options;

namespace July.Panel.Bff.Features.TiempoReal;

public sealed class EventosPanelConsumidor(
    Reparto reparto,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<EventosPanelConsumidor> registro
) : ConsumidorEfimero(conexion, opciones, registro)
{
    protected override IReadOnlyCollection<string> Claves => Reparto.Claves;

    protected override Task RecibirAsync(string clave, ReadOnlyMemory<byte> cuerpo, CancellationToken cancelacion) =>
        reparto.RepartirAsync(clave, cuerpo, cancelacion);
}
