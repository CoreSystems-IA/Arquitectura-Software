using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Dtos.V1;
using July.Services.Notificaciones.Models;

namespace July.Services.Notificaciones.Features.ConsultarAvisos.V1;

public sealed record ListarAvisosConsulta(Lector Lector, bool SoloNoLeidos, DateTimeOffset? AntesDe)
    : IQuery<IReadOnlyList<AvisoDto>>;

public sealed class ListarAvisosManejador(IAvisoRepositorio avisos)
    : IQueryHandler<ListarAvisosConsulta, IReadOnlyList<AvisoDto>>
{
    // shortcut: el cursor es creadoEn; dos avisos en el mismo microsegundo al borde de página se saltarían.
    public const int Pagina = 50;

    public async Task<Result<IReadOnlyList<AvisoDto>>> HandleAsync(
        ListarAvisosConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var filas = await avisos
            .ListarAsync(consulta.Lector, consulta.SoloNoLeidos, consulta.AntesDe, Pagina, cancelacion)
            .ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<AvisoDto>>(filas.Select(f => AvisoDto.De(f.Aviso, f.LeidoEn)).ToList());
    }
}
