using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Simulaciones.Data;

public sealed class SimulacionRepositorio(SimulacionDbContext contexto) : ISimulacionRepositorio
{
    private const int RestriccionUnica = 1; // ORA-00001

    public Task<Models.Simulacion?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion) =>
        contexto.Simulaciones.SingleOrDefaultAsync(s => s.IdSimulacion == idSimulacion, cancelacion);

    public async Task<IReadOnlyList<Models.Simulacion>> DeSolicitudAsync(
        Guid idSolicitud,
        CancellationToken cancelacion
    ) =>
        await contexto
            .Simulaciones.Where(s => s.IdSolicitud == idSolicitud)
            .OrderBy(s => s.CalculadaEn)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);

    public void Agregar(Models.Simulacion simulacion) => contexto.Simulaciones.Add(simulacion);

    public async Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        try
        {
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is OracleException { Number: RestriccionUnica })
        {
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
