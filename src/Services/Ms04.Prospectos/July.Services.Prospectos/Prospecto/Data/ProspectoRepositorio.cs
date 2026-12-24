using July.BuildingBlocks.Security.Cifrado;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.Shared.Data;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Prospectos.Data;

public sealed class ProspectoRepositorio(ProspectosDbContext contexto, CifradorColumna cifrador) : IProspectoRepositorio
{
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

    public void Agregar(Prospecto prospecto) => contexto.Prospectos.Add(prospecto);

    public Task GuardarAsync(CancellationToken cancelacion) => contexto.SaveChangesAsync(cancelacion);
}
