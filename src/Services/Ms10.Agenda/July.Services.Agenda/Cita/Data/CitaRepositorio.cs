using July.Services.Agenda.Contracts;
using July.Services.Agenda.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Agenda.Data;

public sealed class CitaRepositorio(AgendaDbContext contexto) : ICitaRepositorio
{
    public Task<Models.Cita?> ObtenerAsync(Guid idCita, CancellationToken cancelacion) =>
        contexto.Citas.SingleOrDefaultAsync(c => c.IdCita == idCita, cancelacion);

    public Task<Models.Cita?> EnHorarioAsync(string agencia, DateTimeOffset fechaHora, CancellationToken cancelacion) =>
        contexto.Citas.SingleOrDefaultAsync(c => c.Agencia == agencia && c.FechaHora == fechaHora, cancelacion);

    public async Task<IReadOnlyList<Models.Cita>> DeLeadAsync(Guid idLead, CancellationToken cancelacion) =>
        await contexto
            .Citas.Where(c => c.IdLead == idLead)
            .OrderBy(c => c.FechaHora)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Models.Cita>> DeAgenciaAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Citas.Where(c => c.Agencia == agencia && c.FechaHora >= desde && c.FechaHora <= hasta)
            .OrderBy(c => c.FechaHora)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Models.Cita>> DeAsesorAsync(
        Guid idAsesor,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Citas.Where(c =>
                c.FechaHora >= desde
                && c.FechaHora <= hasta
                && contexto.Asesores.Any(a => a.IdLead == c.IdLead && a.IdAsesor == idAsesor)
            )
            .OrderBy(c => c.FechaHora)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Guid>> ConAvisoAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Citas.Where(c => c.ProximoAvisoEn <= ahora)
            .OrderBy(c => c.ProximoAvisoEn)
            .Select(c => c.IdCita)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public Task<Models.AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Asesores.SingleOrDefaultAsync(a => a.IdLead == idLead, cancelacion);

    public void Agregar(Models.Cita cita) => contexto.Citas.Add(cita);

    public void Agregar(Models.AsesorLead asesor) => contexto.Asesores.Add(asesor);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
