using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Leads;
using July.Services.Shared.Prospectos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Entrega.Features.RecibirEvento.V1;

/// <summary>Adapta un evento. Genérico para que Features no dependa del DbContext del servicio.</summary>
public abstract class ConsumidorFicha<TEvento, TContexto>(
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

public sealed class LeadPrecalificadoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadPrecalificadoConsumidor<TContexto>> registro
) : ConsumidorFicha<LeadPrecalificado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadPrecalificado.Clave;
}

public sealed class CitaReservadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaReservadaConsumidor<TContexto>> registro
) : ConsumidorFicha<CitaReservada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms10.cita-reservada";
}

public sealed class CitaReprogramadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaReprogramadaConsumidor<TContexto>> registro
) : ConsumidorFicha<CitaReprogramada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms10.cita-reprogramada";
}

public sealed class AsesorAsignadoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<AsesorAsignadoConsumidor<TContexto>> registro
) : ConsumidorFicha<AsesorAsignado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => AsesorAsignado.Clave;
}

public sealed class ConsentimientoRetiradoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<ConsentimientoRetiradoConsumidor<TContexto>> registro
) : ConsumidorFicha<ConsentimientoRetirado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms04.consentimiento-retirado";
}

public sealed class CitaConfirmadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<CitaConfirmadaConsumidor<TContexto>> registro
) : ConsumidorFicha<CitaConfirmada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => "ms10.cita-confirmada";
}

public sealed class ReactivacionesAgotadasConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<ReactivacionesAgotadasConsumidor<TContexto>> registro
) : ConsumidorFicha<ReactivacionesAgotadas, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => ReactivacionesAgotadas.Clave;
}

public sealed class LeadCerradoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadCerradoConsumidor<TContexto>> registro
) : ConsumidorFicha<LeadCerrado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadCerrado.Clave;
}
