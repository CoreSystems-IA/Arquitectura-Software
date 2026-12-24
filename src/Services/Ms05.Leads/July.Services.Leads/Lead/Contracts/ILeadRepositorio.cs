using July.Services.Leads.Models;

namespace July.Services.Leads.Contracts;

public interface ILeadRepositorio
{
    Task<Lead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion);

    Task<Lead?> BuscarPorConversacionAsync(Guid idConversacion, CancellationToken cancelacion);

    void Agregar(Lead lead);

    /// <summary>
    /// Guarda los cambios y los eventos publicados, en la misma transacción. Devuelve <c>false</c> si una
    /// restricción única lo rechazó; en ese caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
