using July.Services.Leads.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.Contracts;

public interface ILeadRepositorio
{
    Task<Lead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion);

    Task<Lead?> BuscarPorConversacionAsync(Guid idConversacion, CancellationToken cancelacion);

    /// <summary>Por identificador, los posteriores a <paramref name="despuesDe"/>. <c>null</c> no filtra.</summary>
    Task<IReadOnlyList<Lead>> ListarAsync(
        EstadoLead? estado,
        Guid? idAsesor,
        Guid? despuesDe,
        int maximo,
        CancellationToken cancelacion
    );

    void Agregar(Lead lead);

    /// <summary>
    /// Guarda los cambios y los eventos publicados, en la misma transacción. Devuelve <c>false</c> si una
    /// restricción única lo rechazó u otra escritura cambió el estado; en ese caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

/// <summary>Lectura de MS-08.</summary>
public interface ICatalogoLineas
{
    Task<bool> VigenteAsync(string codigo, CancellationToken cancelacion);
}
