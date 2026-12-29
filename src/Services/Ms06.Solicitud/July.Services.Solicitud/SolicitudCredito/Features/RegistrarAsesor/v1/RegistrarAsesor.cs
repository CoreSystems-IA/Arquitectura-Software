using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Asignacion;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Solicitudes.Features.RegistrarAsesor.V1;

public sealed record RegistrarAsesorComando(AsesorAsignado Evento) : ICommand<bool>;

/// <summary>Anota quién atiende el lead. No guarda: lo hace el consumidor, con el inbox.</summary>
public sealed class RegistrarAsesorManejador(ISolicitudRepositorio solicitudes)
    : ICommandHandler<RegistrarAsesorComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarAsesorComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var asesor = await solicitudes.AsesorDeAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        if (asesor is null)
        {
            solicitudes.Agregar(AsesorLead.Nuevo(e.IdLead, e.IdAsesor, e.FechaAsignacion));
        }
        else
        {
            asesor.Cambiar(e.IdAsesor, e.FechaAsignacion);
        }

        return true;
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
    ) =>
        await servicios
            .GetRequiredService<ICommandHandler<RegistrarAsesorComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
}
