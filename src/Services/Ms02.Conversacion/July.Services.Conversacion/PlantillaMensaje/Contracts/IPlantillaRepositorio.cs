using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Contracts;

public interface IPlantillaRepositorio
{
    /// <summary>La versión vigente de un tipo sin clave (guion, aviso o menú).</summary>
    Task<PlantillaMensaje?> VigenteAsync(TipoPlantilla tipo, CancellationToken cancelacion);

    /// <summary>Todas las vigentes, de todos los tipos.</summary>
    Task<IReadOnlyList<PlantillaMensaje>> VigentesAsync(CancellationToken cancelacion);

    /// <summary>Retira la vigente y guarda la nueva en una transacción; <c>false</c> si la versión ya existe.</summary>
    Task<bool> PublicarAsync(PlantillaMensaje plantilla, CancellationToken cancelacion);
}
