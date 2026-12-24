using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Solicitudes.Data;

public sealed class SolicitudRepositorio(SolicitudDbContext contexto) : ISolicitudRepositorio
{
    private const int RestriccionUnica = 1; // ORA-00001

    public Task<SolicitudCredito?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        contexto.Solicitudes.SingleOrDefaultAsync(s => s.IdSolicitud == idSolicitud, cancelacion);

    public Task<SolicitudCredito?> BuscarPorLeadAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Solicitudes.SingleOrDefaultAsync(s => s.IdLead == idLead, cancelacion);

    public void Agregar(SolicitudCredito solicitud) => contexto.Solicitudes.Add(solicitud);

    public async Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        try
        {
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex is DbUpdateConcurrencyException
                || ex.InnerException is OracleException { Number: RestriccionUnica }
            )
        {
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
