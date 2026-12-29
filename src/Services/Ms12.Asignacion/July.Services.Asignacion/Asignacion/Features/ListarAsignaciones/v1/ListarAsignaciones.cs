using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;

namespace July.Services.Asignacion.Features.ListarAsignaciones.V1;

/// <summary><c>IdAsesor</c> limita a sus leads; <c>null</c> los trae todos.</summary>
/// <summary>Con <c>Leads</c> trae esas filas (lectura por lote del panel) e ignora el estado.</summary>
public sealed record ListarAsignacionesConsulta(
    EstadoAsignacion? Estado,
    Guid? IdAsesor,
    IReadOnlyCollection<Guid>? Leads = null
) : IQuery<IReadOnlyList<AsignacionDto>>;

public sealed class ListarAsignacionesManejador(IAsignacionRepositorio asignaciones)
    : IQueryHandler<ListarAsignacionesConsulta, IReadOnlyList<AsignacionDto>>
{
    public const int Maximo = 200;

    public async Task<Result<IReadOnlyList<AsignacionDto>>> HandleAsync(
        ListarAsignacionesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var filas = consulta.Leads is { } leads
            ? await asignaciones.DeLeadsAsync(leads, consulta.IdAsesor, cancelacion).ConfigureAwait(false)
            : await asignaciones
                .ListarAsync(consulta.Estado, consulta.IdAsesor, Maximo, cancelacion)
                .ConfigureAwait(false);
        return filas.Select(AsignacionDto.De).ToList();
    }
}
