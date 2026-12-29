using July.Services.Leads.Contracts;
using July.Services.Leads.Models;
using July.Services.Leads.Shared.Data;
using July.Services.Shared.Enumeraciones;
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

    // Lo más nuevo primero. No por id: RAW(16) guarda el Guid con el orden de bytes de .NET, que no es cronológico.
    public async Task<IReadOnlyList<Lead>> ListarAsync(
        EstadoLead? estado,
        Guid? idAsesor,
        Guid? despuesDe,
        int maximo,
        CancellationToken cancelacion
    )
    {
        var consulta = contexto.Leads.AsNoTracking();
        if (estado is { } e)
        {
            consulta = consulta.Where(l => l.Estado == e);
        }

        if (idAsesor is { } asesor)
        {
            consulta = consulta.Where(l => l.IdAsesor == asesor);
        }

        if (despuesDe is { } cursor)
        {
            var desde = await contexto
                .Leads.Where(l => l.IdLead == cursor)
                .Select(l => (DateTimeOffset?)l.FechaRegistro)
                .SingleOrDefaultAsync(cancelacion)
                .ConfigureAwait(false);
            if (desde is null)
            {
                return [];
            }

            consulta = consulta.Where(l =>
                l.FechaRegistro < desde || (l.FechaRegistro == desde && l.IdLead.CompareTo(cursor) < 0)
            );
        }

        return await consulta
            .OrderByDescending(l => l.FechaRegistro)
            .ThenByDescending(l => l.IdLead)
            .Take(maximo)
            .ToListAsync(cancelacion)
            .ConfigureAwait(false);
    }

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
