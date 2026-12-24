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

    public Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion) =>
        contexto.Mensajes.AnyAsync(m => m.IdExterno == idExterno, cancelacion);

    public Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion) =>
        contexto.Mensajes.SingleOrDefaultAsync(m => m.IdMensaje == idMensaje, cancelacion);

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
