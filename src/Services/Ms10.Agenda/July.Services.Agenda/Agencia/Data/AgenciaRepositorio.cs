using July.Services.Agenda.Contracts;
using July.Services.Agenda.Models;
using July.Services.Agenda.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Agenda.Data;

public sealed class AgenciaRepositorio(AgendaDbContext contexto) : IAgenciaRepositorio
{
    public Task<Models.Agencia?> ObtenerAsync(string codigo, CancellationToken cancelacion) =>
        contexto.Agencias.SingleOrDefaultAsync(a => a.Codigo == codigo, cancelacion);

    public async Task<IReadOnlyList<Models.Agencia>> ActivasAsync(CancellationToken cancelacion) =>
        await contexto
            .Agencias.Where(a => a.Activa)
            .OrderBy(a => a.Codigo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<DateTimeOffset>> PublicadosAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Horarios.Where(h => h.Agencia == agencia && h.FechaHora >= desde && h.FechaHora <= hasta)
            .Select(h => h.FechaHora)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<DateTimeOffset>> LibresAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset? hasta,
        int maximo,
        CancellationToken cancelacion
    )
    {
        var libres = contexto.Horarios.Where(h =>
            h.Agencia == agencia
            && h.FechaHora >= desde
            && !contexto.Citas.Any(c => c.Agencia == h.Agencia && c.FechaHora == h.FechaHora)
        );
        if (hasta is { } limite)
        {
            libres = libres.Where(h => h.FechaHora <= limite);
        }

        return await libres
            .OrderBy(h => h.FechaHora)
            .Select(h => h.FechaHora)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
    }

    public void Agregar(Models.Agencia agencia) => contexto.Agencias.Add(agencia);

    public void Agregar(HorarioAgencia horario) => contexto.Horarios.Add(horario);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
