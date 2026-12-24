using July.Services.Conversaciones.Models;

namespace July.Services.Conversaciones.Contracts;

/// <summary>Al guardar, los eventos pendientes del outbox van en la misma transacción.</summary>
public interface IParametroRepositorio
{
    Task<Parametro?> ObtenerAsync(Guid idParametro, CancellationToken cancelacion);

    Task<Parametro?> BuscarVigenteAsync(string clave, CancellationToken cancelacion);

    Task<IReadOnlyList<Parametro>> VigentesAsync(CancellationToken cancelacion);

    Task<IReadOnlyList<Parametro>> PendientesAsync(string clave, CancellationToken cancelacion);

    /// <summary>Las versiones que ya usa la clave.</summary>
    Task<IReadOnlyList<string>> VersionesAsync(string clave, CancellationToken cancelacion);

    /// <summary><c>false</c> si el identificador o la versión ya existen.</summary>
    Task<bool> ProponerAsync(Parametro parametro, CancellationToken cancelacion);

    /// <summary>Retira la vigente y guarda la aprobada; <c>false</c> si otra petición ganó.</summary>
    Task<bool> PublicarAsync(Parametro parametro, CancellationToken cancelacion);

    /// <summary>Borra la propuesta; <c>false</c> si otra petición la aprobó o la borró antes.</summary>
    Task<bool> DescartarAsync(Parametro parametro, CancellationToken cancelacion);
}
