using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;

namespace July.Services.Agenda.Features.ConsultarCita.V1;

public sealed record ObtenerCitaConsulta(Guid IdCita) : IQuery<CitaDto>;

public sealed record ListarCitasConsulta(Guid IdLead) : IQuery<IReadOnlyList<CitaDto>>;

/// <summary>Con esto July recuerda la cita (CU-08 flujo 2, paso 86).</summary>
public sealed class ListarCitasManejador(ICitaRepositorio citas)
    : IQueryHandler<ListarCitasConsulta, IReadOnlyList<CitaDto>>
{
    public async Task<Result<IReadOnlyList<CitaDto>>> HandleAsync(
        ListarCitasConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var todas = await citas.DeLeadAsync(consulta.IdLead, cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<CitaDto>>([.. todas.Select(CitaDto.De)]);
    }
}

public sealed class ObtenerCitaManejador(ICitaRepositorio citas) : IQueryHandler<ObtenerCitaConsulta, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ObtenerCitaConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var cita = await citas.ObtenerAsync(consulta.IdCita, cancelacion).ConfigureAwait(false);
        return cita is null ? Errores.CitaNoEncontrada : CitaDto.De(cita);
    }
}
