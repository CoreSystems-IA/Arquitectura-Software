using System.Security.Claims;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Notificaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Seguridad;

namespace July.Services.Notificaciones.Features.ConsultarAvisos.V1;

public static class LectorDelToken
{
    /// <summary><c>null</c> sin un <c>sub</c> válido: no hay a quién anotarle la lectura.</summary>
    public static Lector? ALector(this ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        if (!Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id) || id == Guid.Empty)
        {
            return null;
        }

        var roles = Enum.GetValues<RolColaborador>().Where(r => usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.De(r)));
        return new(id, [.. roles], usuario.FindFirst(ClaimsJuly.Agencia)?.Value);
    }
}
