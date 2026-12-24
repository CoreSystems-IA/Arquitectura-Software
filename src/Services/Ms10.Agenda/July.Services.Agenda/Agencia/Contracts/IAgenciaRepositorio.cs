using July.Services.Agenda.Models;

namespace July.Services.Agenda.Contracts;

public interface IAgenciaRepositorio
{
    Task<Agencia?> ObtenerAsync(string codigo, CancellationToken cancelacion);

    /// <summary>Las activas, por código.</summary>
    Task<IReadOnlyList<Agencia>> ActivasAsync(CancellationToken cancelacion);

    /// <summary>Los publicados entre dos instantes, ambos incluidos.</summary>
    Task<IReadOnlyList<DateTimeOffset>> PublicadosAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset hasta,
        CancellationToken cancelacion
    );

    /// <summary>Los publicados sin cita, desde un instante, por fecha.</summary>
    Task<IReadOnlyList<DateTimeOffset>> LibresAsync(
        string agencia,
        DateTimeOffset desde,
        DateTimeOffset? hasta,
        int maximo,
        CancellationToken cancelacion
    );

    void Agregar(Agencia agencia);

    void Agregar(HorarioAgencia horario);

    /// <summary><c>false</c> si otra escritura se adelantó; en ese caso descarta lo pendiente.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
