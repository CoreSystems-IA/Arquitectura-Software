using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Models;
using July.Services.Shared.Notificaciones;

namespace July.Services.Notificaciones.Features.RecibirAviso.V1;

/// <summary>Devuelve <c>true</c> si el aviso era nuevo.</summary>
public sealed record RecibirAvisoComando(EnviarAviso Aviso) : ICommand<bool>;

/// <summary>Guarda el aviso; lo entrega el trabajo. Repetido no crea otro ni reenvía.</summary>
public sealed class RecibirAvisoManejador(IAvisoRepositorio avisos, TimeProvider reloj)
    : ICommandHandler<RecibirAvisoComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RecibirAvisoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var pedido = comando.Aviso;
        if (await avisos.ObtenerAsync(pedido.Id, cancelacion).ConfigureAwait(false) is not null)
        {
            return false;
        }

        avisos.Agregar(
            Aviso.Crear(
                pedido.Id,
                pedido.RolDestino,
                pedido.IdColaboradorDestino,
                pedido.Agencia,
                pedido.Contenido,
                reloj.GetUtcNow()
            )
        );
        return await avisos.GuardarAsync(cancelacion).ConfigureAwait(false);
    }
}
