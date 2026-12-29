using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Conversaciones.Features.EnviarPlantillaCita.V1;

/// <summary>Adapta los eventos de MS-10 y MS-12.</summary>
public abstract class ConsumidorPlantillaCita<TEvento, TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger registro
) : IdempotentConsumer<TEvento, TContexto>(alcances, conexion, opciones, registro)
    where TEvento : IntegrationEvent
    where TContexto : JulyDbContext
{
    protected abstract EnviarPlantillaCitaComando Comando(TEvento evento);

    protected override async Task ProcesarAsync(
        TEvento evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<EnviarPlantillaCitaComando, bool>>()
            .HandleAsync(Comando(evento), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}

public sealed class RecordatorioVencidoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<RecordatorioVencidoConsumidor<TContexto>> registro
) : ConsumidorPlantillaCita<RecordatorioVencido, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => RecordatorioVencido.Clave;

    protected override EnviarPlantillaCitaComando Comando(RecordatorioVencido evento)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return new(TipoPlantilla.Recordatorio, evento.IdLead, evento.Agencia, evento.FechaHora, evento.IdCita);
    }
}

public sealed class ReactivacionSolicitadaConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<ReactivacionSolicitadaConsumidor<TContexto>> registro
) : ConsumidorPlantillaCita<ReactivacionSolicitada, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => ReactivacionSolicitada.Clave;

    protected override EnviarPlantillaCitaComando Comando(ReactivacionSolicitada evento)
    {
        ArgumentNullException.ThrowIfNull(evento);
        return new(TipoPlantilla.Reactivacion, evento.IdLead, evento.Agencia, evento.FechaHora, evento.IdCita);
    }
}
