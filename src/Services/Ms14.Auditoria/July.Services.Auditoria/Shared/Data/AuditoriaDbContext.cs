using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Auditoria.Data;
using July.Services.Auditoria.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Auditoria.Shared.Data;

/// <summary>Esquema <c>ms14</c>. Al guardar, encadena los eventos nuevos.</summary>
public sealed class AuditoriaDbContext(DbContextOptions<AuditoriaDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms14)
{
    public DbSet<EventoBitacora> Eventos => Set<EventoBitacora>();

    public DbSet<Vinculo> Vinculos => Set<Vinculo>();

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    )
    {
        var nuevos = ChangeTracker
            .Entries<EventoBitacora>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .ToList();
        var vinculos = ChangeTracker.Entries<Vinculo>().Where(e => e.State == EntityState.Added).ToList();
        if (nuevos.Count == 0 && vinculos.Count == 0)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
        }

        var transaccion = await Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaccion.ConfigureAwait(false))
        {
            // Un escritor a la vez, hasta el commit: así la cadena no se bifurca ni con varias réplicas.
            await Database
                .ExecuteSqlRawAsync("LOCK TABLE \"MS14\".\"EVENTO\" IN EXCLUSIVE MODE", cancellationToken)
                .ConfigureAwait(false);
            await EncadenarAsync(nuevos, cancellationToken).ConfigureAwait(false);
            foreach (var entrada in vinculos)
            {
                var v = entrada.Entity;
                var yaEsta = await Vinculos
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.Entidad == v.Entidad
                            && x.IdEntidad == v.IdEntidad
                            && x.EntidadPadre == v.EntidadPadre
                            && x.IdPadre == v.IdPadre,
                        cancellationToken
                    )
                    .ConfigureAwait(false);
                if (yaEsta)
                {
                    entrada.State = EntityState.Detached;
                }
            }

            var filas = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
            await transaccion.CommitAsync(cancellationToken).ConfigureAwait(false);
            return filas;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new EventoConfiguracion());
        modelBuilder.ApplyConfiguration(new VinculoConfiguracion());
    }

    private async Task EncadenarAsync(List<EventoBitacora> nuevos, CancellationToken cancelacion)
    {
        if (nuevos.Count == 0)
        {
            return;
        }

        var ultimo = await Eventos
            .AsNoTracking()
            .OrderByDescending(e => e.Secuencia)
            .FirstOrDefaultAsync(cancelacion)
            .ConfigureAwait(false);
        var (secuencia, hash) = (ultimo?.Secuencia ?? 0, ultimo?.Hash);
        var valores = new Dictionary<(string, Guid, string), string?>();
        foreach (var evento in nuevos)
        {
            var clave = (evento.Entidad, evento.IdEntidad, evento.Atributo);
            if (!valores.TryGetValue(clave, out var anterior))
            {
                anterior = await Eventos
                    .Where(e =>
                        e.Entidad == evento.Entidad && e.IdEntidad == evento.IdEntidad && e.Atributo == evento.Atributo
                    )
                    .OrderByDescending(e => e.Secuencia)
                    .Select(e => e.ValorNuevo)
                    .FirstOrDefaultAsync(cancelacion)
                    .ConfigureAwait(false);
            }

            evento.Encadenar(secuencia, hash, anterior);
            (secuencia, hash) = (evento.Secuencia, evento.Hash);
            valores[clave] = evento.ValorNuevo;
        }
    }
}
