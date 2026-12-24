using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Precalificaciones.Data;

public sealed class EmisionRepositorio(PrecalificacionDbContext contexto) : IEmisiones
{
    public Task<bool> EmitidoAsync(Guid idEvento, CancellationToken cancelacion) =>
        contexto.Outbox.AnyAsync(m => m.Id == idEvento, cancelacion);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
