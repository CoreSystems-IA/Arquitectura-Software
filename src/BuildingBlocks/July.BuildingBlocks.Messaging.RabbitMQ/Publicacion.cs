using System.Text;
using July.BuildingBlocks.Persistence.Oracle.Outbox;
using RabbitMQ.Client;

namespace July.BuildingBlocks.Messaging.RabbitMQ;

/// <summary>Lo común de publicar, desde el outbox o directo: mismo exchange y mismo formato de mensaje.</summary>
internal static class Publicacion
{
    public static async Task<IChannel> AbrirPublicadorAsync(
        this ConexionRabbitMq conexion,
        OpcionesRabbitMq config,
        CancellationToken cancelacion
    )
    {
        var canal = await conexion.AbrirCanalAsync(confirmaciones: true, cancelacion).ConfigureAwait(false);
        await canal
            .ExchangeDeclareAsync(
                config.Exchange,
                ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                cancellationToken: cancelacion
            )
            .ConfigureAwait(false);
        return canal;
    }

    public static ValueTask PublicarAsync(
        this IChannel canal,
        OpcionesRabbitMq config,
        OutboxMessage mensaje,
        CancellationToken cancelacion
    )
    {
        var propiedades = new BasicProperties
        {
            MessageId = mensaje.Id.ToString(),
            Type = mensaje.Tipo,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Timestamp = new AmqpTimestamp(mensaje.OcurridoEn.ToUnixTimeSeconds()),
            AppId = config.Servicio,
            Headers = new Dictionary<string, object?> { ["traceparent"] = mensaje.Traceparent },
        };
        return canal.BasicPublishAsync(
            config.Exchange,
            mensaje.ClaveEnrutamiento,
            mandatory: false,
            propiedades,
            Encoding.UTF8.GetBytes(mensaje.Contenido),
            cancelacion
        );
    }
}
