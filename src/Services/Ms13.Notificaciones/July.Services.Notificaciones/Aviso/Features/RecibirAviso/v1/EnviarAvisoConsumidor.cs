using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Notificaciones.Models;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client.Events;

namespace July.Services.Notificaciones.Features.RecibirAviso.V1;

/// <summary>Genérico para que Features no dependa del DbContext del servicio.</summary>
public sealed class EnviarAvisoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<EnviarAvisoConsumidor<TContexto>> registro
) : IdempotentConsumer<EnviarAviso, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms13.enviar-aviso";

    /// <summary>Sin un destino único o sin contenido va directo a fallidos.</summary>
    protected override EnviarAviso Leer(BasicDeliverEventArgs entrega)
    {
        var aviso = base.Leer(entrega);
        return Aviso.EsValido(aviso.RolDestino, aviso.IdColaboradorDestino, aviso.Agencia, aviso.Contenido)
            ? aviso
            : throw new InvalidOperationException("El aviso no tiene un solo destino y un contenido.");
    }

    protected override async Task ProcesarAsync(
        EnviarAviso evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    ) =>
        await servicios
            .GetRequiredService<ICommandHandler<RecibirAvisoComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
}
