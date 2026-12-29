using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Contracts;

public interface IColaboradorRepositorio
{
    Task<Models.Colaborador?> ObtenerAsync(Guid idColaborador, CancellationToken cancelacion);

    Task<bool> CorreoEnUsoAsync(byte[] correoIndice, Guid salvo, CancellationToken cancelacion);

    Task<IReadOnlyList<Models.Colaborador>> ListarAsync(RolColaborador? rol, int maximo, CancellationToken cancelacion);

    /// <summary>Asesores disponibles que atienden la línea, con su versión: se leen antes de contar su carga.</summary>
    Task<IReadOnlyList<AsesorComercial>> DisponiblesAsync(string linea, CancellationToken cancelacion);

    void Agregar(Models.Colaborador colaborador);

    /// <summary><c>false</c> si otro escribió antes o choca con una clave única; descarta lo pendiente.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
