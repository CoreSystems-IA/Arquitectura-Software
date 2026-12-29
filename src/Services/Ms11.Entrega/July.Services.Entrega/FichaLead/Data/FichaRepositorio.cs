using July.Services.Entrega.Contracts;
using July.Services.Entrega.Models;
using July.Services.Entrega.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Entrega.Data;

public sealed class FichaRepositorio(EntregaDbContext contexto) : IFichaRepositorio
{
    public Task<FichaLead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Fichas.SingleOrDefaultAsync(f => f.IdLead == idLead, cancelacion);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Fichas.Where(f => f.ProximoIntento <= ahora)
            .OrderBy(f => f.ProximoIntento)
            .Select(f => f.IdLead)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<FichaLead>> DelProspectoAsync(Guid idProspecto, CancellationToken cancelacion) =>
        await contexto.Fichas.Where(f => f.IdProspecto == idProspecto).ToListAsync(cancelacion).ConfigureAwait(false);

    public void Agregar(FichaLead ficha) => contexto.Fichas.Add(ficha);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
