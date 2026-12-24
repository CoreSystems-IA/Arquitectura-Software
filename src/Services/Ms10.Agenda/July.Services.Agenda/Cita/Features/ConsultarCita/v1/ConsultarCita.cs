using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;

namespace July.Services.Agenda.Features.ConsultarCita.V1;

public sealed record ObtenerCitaConsulta(Guid IdCita) : IQuery<CitaDto>;

public sealed class ObtenerCitaManejador(ICitaRepositorio citas) : IQueryHandler<ObtenerCitaConsulta, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ObtenerCitaConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var cita = await citas.ObtenerAsync(consulta.IdCita, cancelacion).ConfigureAwait(false);
        return cita is null ? Errores.CitaNoEncontrada : CitaDto.De(cita);
    }
}
