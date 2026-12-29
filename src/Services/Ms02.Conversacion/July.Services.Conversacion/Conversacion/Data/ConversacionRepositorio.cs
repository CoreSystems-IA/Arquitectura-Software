using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Conversaciones.Data;

public sealed class ConversacionRepositorio(ConversacionDbContext contexto) : IConversacionRepositorio
{
    public Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion) =>
        contexto.Conversaciones.SingleOrDefaultAsync(c => c.IdConversacion == idConversacion, cancelacion);

    public Task<Conversacion?> ObtenerConHistorialAsync(Guid idConversacion, CancellationToken cancelacion) =>
        contexto
            .Conversaciones.Include(c => c.Historial.OrderBy(m => m.FechaHora))
            .AsSplitQuery()
            .SingleOrDefaultAsync(c => c.IdConversacion == idConversacion, cancelacion);

    public Task<Conversacion?> BuscarAbiertaAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion) =>
        contexto.Conversaciones.SingleOrDefaultAsync(
            c => c.IdProspecto == idProspecto && c.Canal == canal && c.Estado != EstadoConversacion.Cerrada,
            cancelacion
        );

    public async Task<IReadOnlyList<Conversacion>> DeAsesorAsync(
        Guid idAsesor,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Conversaciones.AsNoTracking()
            .Where(c =>
                (c.IdAsesorAsignado == idAsesor && c.Estado != EstadoConversacion.Cerrada)
                || (c.Estado == EstadoConversacion.Activa && c.UltimoPaso == Pasos.Derivada)
            )
            .OrderByDescending(c => c.FechaUltimaActividad)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion) =>
        contexto.Mensajes.AnyAsync(m => m.IdExterno == idExterno, cancelacion);

    public Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion) =>
        contexto.Mensajes.SingleOrDefaultAsync(m => m.IdMensaje == idMensaje, cancelacion);

    public async Task<IReadOnlyList<string>> OpcionesOfrecidasAsync(Guid idConversacion, CancellationToken cancelacion)
    {
        var ultimo = await contexto
            .Mensajes.AsNoTracking()
            .Where(m => m.IdConversacion == idConversacion && m.Emisor == Emisor.July && m.Tipo == TipoMensaje.Texto)
            .OrderByDescending(m => m.FechaHora)
            .FirstOrDefaultAsync(cancelacion)
            .ConfigureAwait(false);
        return ultimo is null ? [] : [.. ultimo.Opciones.Select(o => o.Texto)];
    }

    public async Task<IReadOnlyList<Guid>> VencidasAsync(
        DateTimeOffset limite,
        int omitir,
        int cuantas,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Conversaciones.Where(c =>
                c.Estado == EstadoConversacion.Activa
                && c.FechaUltimaActividad <= limite
                && Pasos.EsperanRespuesta.Contains(c.UltimoPaso)
            )
            .OrderBy(c => c.FechaUltimaActividad)
            .ThenBy(c => c.IdConversacion)
            .Select(c => c.IdConversacion)
            .Skip(omitir)
            .Take(cuantas)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public void Agregar(Conversacion conversacion) => contexto.Conversaciones.Add(conversacion);

    public async Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        try
        {
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || Choques.EsRestriccionUnica(ex))
        {
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}

internal static class Choques
{
    private const int RestriccionUnica = 1; // ORA-00001

    public static bool EsRestriccionUnica(Exception ex) =>
        ex is OracleException { Number: RestriccionUnica }
        || ex.InnerException is OracleException { Number: RestriccionUnica };
}
