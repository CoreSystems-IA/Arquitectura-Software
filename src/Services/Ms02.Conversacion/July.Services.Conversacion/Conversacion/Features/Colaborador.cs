using System.Security.Claims;

namespace July.Services.Conversaciones.Features;

public static class ColaboradorActual
{
    /// <summary>
    /// El <c>sub</c> del JWT interno: nunca llega en el cuerpo. Sin un identificador válido devuelve vacío,
    /// que no coincide con ninguna conversación.
    /// </summary>
    public static Guid IdColaborador(this ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        return Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
    }
}
