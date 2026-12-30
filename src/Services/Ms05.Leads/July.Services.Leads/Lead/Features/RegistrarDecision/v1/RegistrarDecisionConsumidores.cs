using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Solicitudes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Leads.Features.RegistrarDecision.V1;

public sealed class PrioridadCalculadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<PrioridadCalculadaConsumidor<TContexto>> registro
) : IdempotentConsumer<PrioridadCalculada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => PrioridadCalculada.Clave;

    protected override async Task ProcesarAsync(
        PrioridadCalculada evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    ) =>
        Comprobar(
            await servicios
                .GetRequiredService<ICommandHandler<RegistrarPrioridadComando, bool>>()
                .HandleAsync(new(evento), cancelacion)
                .ConfigureAwait(false)
        );

    /// <summary>La excepción manda el mensaje a la cola de fallidos.</summary>
    private static void Comprobar(Result<bool> resultado)
    {
        if (resultado.Fallo)
        {
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}

public sealed class AsesorAsignadoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<AsesorAsignadoConsumidor<TContexto>> registro
) : IdempotentConsumer<AsesorAsignado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => AsesorAsignado.Clave;

    protected override async Task ProcesarAsync(
        AsesorAsignado evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<RegistrarAsesorComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}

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
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<RegistrarAceptacionComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}

public sealed class LeadSincronizadoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadSincronizadoConsumidor<TContexto>> registro
) : IdempotentConsumer<LeadSincronizado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadSincronizado.Clave;

    protected override async Task ProcesarAsync(
        LeadSincronizado evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<RegistrarCrmComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}

public sealed class ReactivacionSolicitadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<ReactivacionSolicitadaConsumidor<TContexto>> registro
) : IdempotentConsumer<ReactivacionSolicitada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => ReactivacionSolicitada.Clave;

    protected override async Task ProcesarAsync(
        ReactivacionSolicitada evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<RegistrarReactivacionComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}

public sealed class SolicitudResueltaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<SolicitudResueltaConsumidor<TContexto>> registro
) : IdempotentConsumer<SolicitudResuelta, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => SolicitudResuelta.Clave;

    protected override async Task ProcesarAsync(
        SolicitudResuelta evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<RegistrarResolucionComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
