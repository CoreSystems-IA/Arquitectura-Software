using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Shared.Canales;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>Adapta el evento de MS-01. Genérico para que Features no dependa del DbContext del servicio.</summary>
public sealed class MensajeRecibidoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<MensajeRecibidoConsumidor<TContexto>> registro
) : IdempotentConsumer<MensajeRecibido, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => MensajeRecibido.Clave;

    protected override async Task ProcesarAsync(
        MensajeRecibido evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        var resultado = await servicios
            .GetRequiredService<ICommandHandler<AtenderMensajeComando, bool>>()
            .HandleAsync(
                new(DatosCifrados.Revelar(evento, servicios.GetRequiredService<CifradorColumna>())),
                cancelacion
            )
            .ConfigureAwait(false);
        if (resultado.Fallo)
        {
            // La excepción manda el mensaje a la cola de fallidos.
            throw new InvalidOperationException(resultado.Error.Codigo);
        }
    }

    protected override async Task AlAgotarAsync(
        MensajeRecibido evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    )
    {
        // Una respuesta por mensaje del canal, aunque se vuelva a entregar. Se guarda junto con ella.
        const string Marca = "ms02-conversacion.sin-atender";
        var clave = AtenderMensajeManejador.IdDeterminista(evento.IdExterno);
        if (await contexto.YaProcesadoAsync(clave, Marca, cancelacion).ConfigureAwait(false))
        {
            return;
        }

        await servicios
            .GetRequiredService<ICommandHandler<AvisarFalloComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
        contexto.MarcarProcesado(clave, Marca);
    }
}
