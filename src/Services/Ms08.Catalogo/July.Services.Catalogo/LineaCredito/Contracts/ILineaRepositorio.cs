using July.Services.Catalogo.Models;

namespace July.Services.Catalogo.Contracts;

public interface ILineaRepositorio
{
    /// <summary>Las vigentes, ordenadas por código.</summary>
    Task<IReadOnlyList<LineaCredito>> VigentesAsync(CancellationToken cancelacion);

    Task<LineaCredito?> BuscarVigenteAsync(string codigo, CancellationToken cancelacion);

    Task<LineaCredito?> ObtenerVersionAsync(Guid idLineaVersion, CancellationToken cancelacion);

    Task<IReadOnlyList<string>> CodigosAsync(CancellationToken cancelacion);

    Task<int> ContarVersionesAsync(string codigo, CancellationToken cancelacion);

    Task<LineaTasa?> TasaAsync(string clave, CancellationToken cancelacion);

    void Agregar(LineaCredito version);

    void Agregar(Linea linea);

    void Agregar(LineaTasa tasa);

    /// <summary>
    /// Guarda los cambios y los eventos en una transacción. <c>false</c> si otra escritura se adelantó (clave
    /// única o tasa cambiada); en ese caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
