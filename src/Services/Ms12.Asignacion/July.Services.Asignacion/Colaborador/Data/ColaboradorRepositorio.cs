using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Models;
using July.Services.Asignacion.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Asignacion.Data;

public sealed class ColaboradorRepositorio(AsignacionDbContext contexto) : IColaboradorRepositorio
{
    public Task<Models.Colaborador?> ObtenerAsync(Guid idColaborador, CancellationToken cancelacion) =>
        contexto.Colaboradores.SingleOrDefaultAsync(c => c.IdColaborador == idColaborador, cancelacion);

    public async Task<bool> CorreoEnUsoAsync(byte[] correoIndice, Guid salvo, CancellationToken cancelacion) =>
        await contexto
            .Colaboradores.Where(c => c.CorreoIndice == correoIndice && c.IdColaborador != salvo)
            .CountAsync(cancelacion)
            .ConfigureAwait(false) > 0;

    public async Task<IReadOnlyList<Models.Colaborador>> ListarAsync(
        RolColaborador? rol,
        int maximo,
        CancellationToken cancelacion
    )
    {
        var consulta = contexto.Colaboradores.AsNoTracking();
        if (rol is { } r)
        {
            consulta = consulta.Where(c => c.Rol == r);
        }

        return await consulta.OrderBy(c => c.Nombre).Take(maximo).ToListAsync(cancelacion).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AsesorComercial>> DisponiblesAsync(string linea, CancellationToken cancelacion) =>
        await contexto
            .Asesores.Where(a =>
                a.Disponible && EF.Property<List<AsesorLinea>>(a, "_lineas").Any(l => l.LineaCodigo == linea)
            )
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public void Agregar(Models.Colaborador colaborador) => contexto.Colaboradores.Add(colaborador);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
