using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Conversaciones.Contracts;
using July.Services.Shared.Leads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Conversaciones.Features.CerrarConversacion.V1;

public sealed record CerrarConversacionComando(Guid IdConversacion) : ICommand<bool>;

/// <summary>CU-08 flujo 3, paso 51: el lead cerrado cierra su conversación. No guarda: lo hace el consumidor.</summary>
public sealed class CerrarConversacionManejador(IConversacionRepositorio conversaciones)
    : ICommandHandler<CerrarConversacionComando, bool>
{
    public async Task<Result<bool>> HandleAsync(CerrarConversacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var c = await conversaciones.ObtenerAsync(comando.IdConversacion, cancelacion).ConfigureAwait(false);
        if (c is null)
        {
            return Errores.NoEncontrada;
        }

        c.Cerrar();
        return true;
    }
}

public sealed class LeadCerradoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadCerradoConsumidor<TContexto>> registro
) : IdempotentConsumer<LeadCerrado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadCerrado.Clave;

    protected override async Task ProcesarAsync(
        LeadCerrado evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(evento);
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<CerrarConversacionComando, bool>>()
            .HandleAsync(new(evento.IdConversacion), cancelacion)
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }
}
