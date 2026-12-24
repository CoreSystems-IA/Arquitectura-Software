using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Dtos.V1;

public sealed record PlantillaDto(
    Guid IdPlantilla,
    TipoPlantilla Tipo,
    string? Clave,
    string Version,
    string Texto,
    IReadOnlyList<string> Opciones,
    string? PlantillaProveedor,
    DateTimeOffset PublicadoEn
)
{
    public static PlantillaDto De(PlantillaMensaje p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new(
            p.IdPlantilla,
            p.Tipo,
            p.Clave,
            p.Version,
            p.Texto,
            [.. p.Opciones.OrderBy(o => o.Orden).Select(o => o.Texto)],
            p.PlantillaProveedor,
            p.PublicadoEn
        );
    }
}
