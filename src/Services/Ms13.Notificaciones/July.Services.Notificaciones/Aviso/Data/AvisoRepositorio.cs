using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Models;
using July.Services.Notificaciones.Shared.Data;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Notificaciones.Data;

public sealed class AvisoRepositorio(NotificacionesDbContext contexto) : IAvisoRepositorio
{
    public Task<Aviso?> ObtenerAsync(Guid idAviso, CancellationToken cancelacion) =>
        contexto.Avisos.SingleOrDefaultAsync(a => a.Id == idAviso, cancelacion);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(
        DateTimeOffset ahora,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Avisos.Where(a => a.Estado == EstadoAviso.Pendiente && a.ProximoIntento <= ahora)
            .OrderBy(a => a.ProximoIntento)
            .Select(a => a.Id)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<AvisoLeido>> ListarAsync(
        Lector lector,
        bool soloNoLeidos,
        DateTimeOffset? antesDe,
        int maximo,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(lector);
        var yo = lector.IdColaborador;
        var consulta = contexto.Avisos.AsNoTracking().Where(lector.Visibles());
        if (antesDe is { } antes)
        {
            consulta = consulta.Where(a => a.CreadoEn < antes);
        }

        if (soloNoLeidos)
        {
            consulta = consulta.Where(a => !contexto.Lecturas.Any(l => l.IdAviso == a.Id && l.IdColaborador == yo));
        }

        var avisos = await consulta
            .OrderByDescending(a => a.CreadoEn)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
        var ids = avisos.Select(a => a.Id).ToList();
        var leidos = await contexto
            .Lecturas.AsNoTracking()
            .Where(l => l.IdColaborador == yo && ids.Contains(l.IdAviso))
            .ToDictionaryAsync(l => l.IdAviso, l => l.LeidoEn, cancelacion)
            .ConfigureAwait(false);
        return avisos.Select(a => new AvisoLeido(a, leidos.TryGetValue(a.Id, out var en) ? en : null)).ToList();
    }

    public async Task<DateTimeOffset?> LeidoEnAsync(Guid idAviso, Guid idColaborador, CancellationToken cancelacion) =>
        (
            await contexto
                .Lecturas.AsNoTracking()
                .SingleOrDefaultAsync(l => l.IdAviso == idAviso && l.IdColaborador == idColaborador, cancelacion)
                .ConfigureAwait(false)
        )?.LeidoEn;

    public void Agregar(Aviso aviso) => contexto.Avisos.Add(aviso);

    public void Agregar(EnvioAviso envio) => contexto.Envios.Add(envio);

    public void Agregar(LecturaAviso lectura) => contexto.Lecturas.Add(lectura);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => contexto.GuardarSinChoqueAsync(cancelacion);
}
