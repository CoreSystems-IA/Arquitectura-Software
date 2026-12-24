using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Canales.Contracts;
using July.Services.Canales.Models;
using July.Services.Canales.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Canales.Data;

public sealed class CampanasRepositorio(CanalesDbContext contexto) : ICampanas
{
    public async Task<Campana?> BuscarVigenteAsync(string codigo, DateOnly fecha, CancellationToken cancelacion)
    {
        var campana = await contexto
            .Set<Campana>()
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Codigo == codigo, cancelacion)
            .ConfigureAwait(false);
        return campana?.EstaVigente(fecha) == true ? campana : null;
    }
}

public sealed class RegistroEntrantes(CanalesDbContext contexto) : IRegistroEntrantes
{
    public async Task<bool> YaRegistradoAsync(Guid idMensaje, CancellationToken cancelacion) =>
        await contexto.Outbox.CountAsync(m => m.Id == idMensaje, cancelacion).ConfigureAwait(false) > 0;

    public Task GuardarAsync(CancellationToken cancelacion) => contexto.SaveChangesAsync(cancelacion);
}
