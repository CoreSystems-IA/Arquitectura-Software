using July.Services.Shared.Enumeraciones;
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

    public async Task<IReadOnlyList<SolicitudCredito>> PorEstadoAsync(
        IReadOnlyCollection<EstadoSolicitud> estados,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Solicitudes.AsNoTracking()
            .Where(s => estados.Contains(s.Estado))
            .OrderByDescending(s => s.CreadaEn)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<SolicitudCredito>> DeAsesorAsync(
        Guid idAsesor,
        EstadoSolicitud? estado,
        int maximo,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Solicitudes.AsNoTracking()
            .Where(s => contexto.Asesores.Any(a => a.IdLead == s.IdLead && a.IdAsesor == idAsesor))
            .Where(s => estado == null || s.Estado == estado)
            .OrderByDescending(s => s.CreadaEn)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public Task<AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Asesores.SingleOrDefaultAsync(a => a.IdLead == idLead, cancelacion);

    public void Agregar(SolicitudCredito solicitud) => contexto.Solicitudes.Add(solicitud);

    public void Agregar(AsesorLead asesor) => contexto.Asesores.Add(asesor);

    public async Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        try
        {
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex is DbUpdateConcurrencyException
                // Con varias filas a la vez llega como ORA-24381, con el ORA-00001 dentro.
                || (
                    ex.InnerException is OracleException oracle
                    && oracle.Errors.Cast<OracleError>().Any(e => e.Number == RestriccionUnica)
                )
            )
        {
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
