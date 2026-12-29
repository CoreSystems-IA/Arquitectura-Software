using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Features.ListarColaboradores.V1;

public sealed record ListarColaboradoresConsulta(RolColaborador? Rol) : IQuery<IReadOnlyList<ColaboradorDto>>;

public sealed class ListarColaboradoresManejador(
    IColaboradorRepositorio colaboradores,
    IAsignacionRepositorio asignaciones
) : IQueryHandler<ListarColaboradoresConsulta, IReadOnlyList<ColaboradorDto>>
{
    public const int Maximo = 500;

    public async Task<Result<IReadOnlyList<ColaboradorDto>>> HandleAsync(
        ListarColaboradoresConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var filas = await colaboradores.ListarAsync(consulta.Rol, Maximo, cancelacion).ConfigureAwait(false);
        var asesores = filas.OfType<AsesorComercial>().Select(a => a.IdColaborador).ToList();
        var cargas = await asignaciones.CargasAsync(asesores, cancelacion).ConfigureAwait(false);
        return filas
            .Select(c => ColaboradorDto.De(c, c is AsesorComercial ? cargas.GetValueOrDefault(c.IdColaborador) : null))
            .ToList();
    }
}
