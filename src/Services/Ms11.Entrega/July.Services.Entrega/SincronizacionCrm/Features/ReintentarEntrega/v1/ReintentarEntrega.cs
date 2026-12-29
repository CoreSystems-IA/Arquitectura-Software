using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Dtos.V1;

namespace July.Services.Entrega.Features.ReintentarEntrega.V1;

public sealed record ReintentarEntregaComando(Guid IdLead) : ICommand<EntregaDto>;

public sealed class ReintentarEntregaManejador(ISincronizacionRepositorio entregas, TimeProvider reloj)
    : ICommandHandler<ReintentarEntregaComando, EntregaDto>
{
    public async Task<Result<EntregaDto>> HandleAsync(ReintentarEntregaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var entrega = await entregas.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
        if (entrega is null)
        {
            return Error.NoEncontrado("MS11.ENTREGA_NO_ENCONTRADA", "El lead no tiene envío al CRM.");
        }

        if (!entrega.Reintentar(reloj.GetUtcNow()))
        {
            return Error.Conflicto("MS11.ENTREGA_CANCELADA", "El prospecto retiró el consentimiento.");
        }

        if (!await entregas.GuardarAsync(cancelacion).ConfigureAwait(false))
        {
            return Error.Conflicto("MS11.ENTREGA_CAMBIO", "El envío cambió mientras tanto. Repite la petición.");
        }

        return EntregaDto.De(entrega);
    }
}
