using July.Services.Leads.Contracts;
using July.Services.Leads.Models;
using July.Services.Leads.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Leads.Data;

public sealed class LeadRepositorio(LeadsDbContext contexto) : ILeadRepositorio
{
    private const int RestriccionUnica = 1; // ORA-00001

    public Task<Lead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        contexto.Leads.SingleOrDefaultAsync(l => l.IdLead == idLead, cancelacion);

    public Task<Lead?> BuscarPorConversacionAsync(Guid idConversacion, CancellationToken cancelacion) =>
        contexto.Leads.SingleOrDefaultAsync(l => l.IdConversacion == idConversacion, cancelacion);

    public void Agregar(Lead lead) => contexto.Leads.Add(lead);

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
            // El lead y su evento seguirían pendientes y volverían a fallar.
            contexto.ChangeTracker.Clear();
            return false;
        }
    }
}
