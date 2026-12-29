using July.Services.Agenda.Models;

namespace July.Services.Agenda.Contracts;

public interface ICitaRepositorio
{
    Task<Cita?> ObtenerAsync(Guid idCita, CancellationToken cancelacion);

    /// <summary>La cita que ocupa ese horario, si la hay.</summary>
    Task<Cita?> EnHorarioAsync(string agencia, DateTimeOffset fechaHora, CancellationToken cancelacion);

    /// <summary>Las del lead, por fecha.</summary>
    Task<IReadOnlyList<Cita>> DeLeadAsync(Guid idLead, CancellationToken cancelacion);

    /// <summary>Las de la agencia en el rango, por fecha.</summary>
    Task<IReadOnlyList<Cita>> DeAgenciaAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        int maximo,
        CancellationToken cancelacion
    );

    /// <summary>Las de los leads del asesor en el rango, por fecha.</summary>
    Task<IReadOnlyList<Cita>> DeAsesorAsync(
        Guid idAsesor,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        int maximo,
        CancellationToken cancelacion
    );

    /// <summary>Las que tienen un aviso por dar, las que más esperan primero.</summary>
    Task<IReadOnlyList<Guid>> ConAvisoAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion);

    /// <summary>El asesor del lead según MS-12; <c>null</c> si no se sabe.</summary>
    Task<AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion);

    void Agregar(Cita cita);

    void Agregar(AsesorLead asesor);

    /// <summary>
    /// Guarda la cita y sus eventos en una transacción. <c>false</c> si otra escritura se adelantó (identificador,
    /// horario o versión); en ese caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
