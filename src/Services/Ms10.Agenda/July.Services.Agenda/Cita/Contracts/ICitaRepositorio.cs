using July.Services.Agenda.Models;

namespace July.Services.Agenda.Contracts;

public interface ICitaRepositorio
{
    Task<Cita?> ObtenerAsync(Guid idCita, CancellationToken cancelacion);

    /// <summary>La cita que ocupa ese horario, si la hay.</summary>
    Task<Cita?> EnHorarioAsync(string agencia, DateTimeOffset fechaHora, CancellationToken cancelacion);

    /// <summary>Las del lead, por fecha.</summary>
    Task<IReadOnlyList<Cita>> DeLeadAsync(Guid idLead, CancellationToken cancelacion);

    void Agregar(Cita cita);

    /// <summary>
    /// Guarda la cita y sus eventos en una transacción. <c>false</c> si otra escritura se adelantó (identificador,
    /// horario o versión); en ese caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
