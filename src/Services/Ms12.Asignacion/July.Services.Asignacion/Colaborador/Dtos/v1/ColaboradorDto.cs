using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Dtos.V1;

/// <summary>Sin el correo: solo se guarda. <c>Lineas</c>, <c>Disponible</c> y <c>CargaActual</c> son de asesores.</summary>
public sealed record ColaboradorDto(
    Guid IdColaborador,
    string Nombre,
    RolColaborador Rol,
    string? Agencia,
    IReadOnlyList<string>? Lineas,
    bool? Disponible,
    int? CargaActual
)
{
    public static ColaboradorDto De(Models.Colaborador c, int? carga = null)
    {
        ArgumentNullException.ThrowIfNull(c);
        var asesor = c as AsesorComercial;
        return new(c.IdColaborador, c.Nombre, c.Rol, c.Agencia, asesor?.Productos, asesor?.Disponible, carga);
    }
}
