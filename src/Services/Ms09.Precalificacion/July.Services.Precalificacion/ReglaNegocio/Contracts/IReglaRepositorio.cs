using July.Services.Precalificaciones.Models;

namespace July.Services.Precalificaciones.Contracts;

public interface IReglaRepositorio
{
    Task<ReglaNegocio?> VigenteAsync(CancellationToken cancelacion);

    Task<ReglaNegocio?> ObtenerAsync(Guid idRegla, CancellationToken cancelacion);

    Task<int> ContarAsync(CancellationToken cancelacion);

    void Agregar(ReglaNegocio regla);

    /// <summary><c>false</c> si otra publicación se adelantó; en ese caso descarta lo pendiente.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
