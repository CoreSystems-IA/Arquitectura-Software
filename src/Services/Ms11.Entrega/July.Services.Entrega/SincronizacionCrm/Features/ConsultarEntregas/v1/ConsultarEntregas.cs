using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Dtos.V1;
using July.Services.Entrega.Models;

namespace July.Services.Entrega.Features.ConsultarEntregas.V1;

public sealed record ListarEntregasConsulta(EstadoSincronizacion? Estado) : IQuery<IReadOnlyList<EntregaDto>>;

public sealed class ListarEntregasManejador(ISincronizacionRepositorio entregas)
    : IQueryHandler<ListarEntregasConsulta, IReadOnlyList<EntregaDto>>
{
    // shortcut: solo las 100 que cambiaron hace menos; paginar cuando el panel lo pida.
    public const int Pagina = 100;

    public async Task<Result<IReadOnlyList<EntregaDto>>> HandleAsync(
        ListarEntregasConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var filas = await entregas.ListarAsync(consulta.Estado, Pagina, cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<EntregaDto>>(filas.Select(EntregaDto.De).ToList());
    }
}
