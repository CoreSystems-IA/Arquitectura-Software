using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Agenda;
using July.Services.Shared.Entrega;
using July.Services.Shared.Leads;
using July.Services.Shared.Solicitudes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Asignacion.Features.RecibirEvento.V1;

/// <summary>Adapta un evento. Genérico para que Features no dependa del DbContext del servicio.</summary>
public abstract class ConsumidorAsignacion<TEvento, TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger registro
) : IdempotentConsumer<TEvento, TContexto>(alcances, conexion, opciones, registro)
    where TEvento : IntegrationEvent
    where TContexto : JulyDbContext
{
    protected override async Task ProcesarAsync(
        TEvento evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    ) =>
        await servicios
            .GetRequiredService<ICommandHandler<RecibirEventoComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
}

public sealed class LeadSincronizadoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadSincronizadoConsumidor<TContexto>> registro
) : ConsumidorAsignacion<LeadSincronizado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadSincronizado.Clave;
}

public sealed class SincronizacionFallidaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<SincronizacionFallidaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<SincronizacionFallida, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => SincronizacionFallida.Clave;
}

public sealed class CitaReservadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaReservadaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<CitaReservada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms10.cita-reservada";
}

public sealed class CitaReprogramadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaReprogramadaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<CitaReprogramada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms10.cita-reprogramada";
}

public sealed class LeadCerradoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadCerradoConsumidor<TContexto>> registro
) : ConsumidorAsignacion<LeadCerrado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadCerrado.Clave;
}

public sealed class CitaConfirmadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaConfirmadaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<CitaConfirmada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms10.cita-confirmada";
}

public sealed class RecordatorioSinRespuestaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<RecordatorioSinRespuestaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<RecordatorioSinRespuesta, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => RecordatorioSinRespuesta.Clave;
}

public sealed class CitaAtendidaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaAtendidaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<CitaAtendida, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => CitaAtendida.Clave;
}

public sealed class SolicitudResueltaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<SolicitudResueltaConsumidor<TContexto>> registro
) : ConsumidorAsignacion<SolicitudResuelta, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => SolicitudResuelta.Clave;
}
