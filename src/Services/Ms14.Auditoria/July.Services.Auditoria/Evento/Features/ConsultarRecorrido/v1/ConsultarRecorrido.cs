using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Dtos.V1;

namespace July.Services.Auditoria.Features.ConsultarRecorrido.V1;

public sealed record ConsultarRecorridoConsulta(Guid IdLead) : IQuery<IReadOnlyList<EventoDto>>;

/// <summary>Todo lo del lead y lo que cuelga de él, en orden de ocurrencia (C3).</summary>
public sealed class ConsultarRecorridoManejador(IBitacoraRepositorio bitacora)
    : IQueryHandler<ConsultarRecorridoConsulta, IReadOnlyList<EventoDto>>
{
    public async Task<Result<IReadOnlyList<EventoDto>>> HandleAsync(
        ConsultarRecorridoConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var hijos = await bitacora.HijosAsync("Lead", [consulta.IdLead], cancelacion).ConfigureAwait(false);
        var nietos = await bitacora
            .HijosAsync(
                "SolicitudCredito",
                [.. hijos.Where(h => h.Entidad == "SolicitudCredito").Select(h => h.IdEntidad)],
                cancelacion
            )
            .ConfigureAwait(false);
        var suyas = hijos
            .Concat(nietos)
            .Select(v => (v.Entidad, v.IdEntidad))
            .Append(("Lead", consulta.IdLead))
            .ToHashSet();

        var eventos = await bitacora.DeAsync([.. suyas.Select(s => s.Item2)], cancelacion).ConfigureAwait(false);
        EventoDto[] recorrido = [.. eventos.Where(e => suyas.Contains((e.Entidad, e.IdEntidad))).Select(EventoDto.De)];
        return recorrido.Length == 0
            ? Error.NoEncontrado("MS14.RECORRIDO_NO_ENCONTRADO", "No hay nada anotado de ese lead.")
            : Result.Ok<IReadOnlyList<EventoDto>>(recorrido);
    }
}
