using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Models;
using July.Services.Asignacion.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Asignacion.Data;

public sealed class ReglaRepositorio(AsignacionDbContext contexto) : IReglaRepositorio
{
    public Task<ReglaNegocio?> VigenteAsync(CancellationToken cancelacion) =>
        contexto.Reglas.SingleOrDefaultAsync(r => r.Vigente, cancelacion);

    public Task<ReglaNegocio?> ObtenerAsync(Guid idRegla, CancellationToken cancelacion) =>
        contexto.Reglas.SingleOrDefaultAsync(r => r.IdRegla == idRegla, cancelacion);

    public Task<int> ContarAsync(CancellationToken cancelacion) => contexto.Reglas.CountAsync(cancelacion);

    public void Agregar(ReglaNegocio regla) => contexto.Reglas.Add(regla);

    // EF actualiza antes de insertar: la regla vieja suelta la vigencia antes de que entre la nueva.
    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
