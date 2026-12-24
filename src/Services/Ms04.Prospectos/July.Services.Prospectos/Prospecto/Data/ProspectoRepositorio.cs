using July.BuildingBlocks.Security.Cifrado;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Oracle.ManagedDataAccess.Client;

namespace July.Services.Prospectos.Data;

public sealed class ProspectoRepositorio(ProspectosDbContext contexto, CifradorColumna cifrador) : IProspectoRepositorio
{
    private const int RestriccionUnica = 1; // ORA-00001

    public Task<Prospecto?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion) =>
        contexto.Prospectos.SingleOrDefaultAsync(p => p.IdProspecto == idProspecto, cancelacion);

    public Task<Prospecto?> BuscarPorTelefonoWhatsappAsync(string telefono, CancellationToken cancelacion)
    {
        var indice = cifrador.Indice(telefono);
        return contexto
            .Prospectos.Where(p =>
                p.Canal == TipoCanal.Whatsapp
                && EF.Property<byte[]?>(p, ProspectoConfiguracion.TelefonoIndice) == indice
            )
            .OrderBy(p => p.CreadoEn)
            .FirstOrDefaultAsync(cancelacion);
    }

    public async Task<bool> CrearAsync(Prospecto prospecto, CancellationToken cancelacion)
    {
        contexto.Prospectos.Add(prospecto);
        try
        {
            await contexto.SaveChangesAsync(cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is OracleException { Number: RestriccionUnica })
        {
            // El alta rechazada seguiría pendiente.
            contexto.ChangeTracker.Clear();
            return false;
        }
    }

    public Task GuardarAsync(CancellationToken cancelacion) => contexto.SaveChangesAsync(cancelacion);
}
