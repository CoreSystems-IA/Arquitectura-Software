using July.Services.Notificaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Notificaciones.Dtos.V1;

public sealed record AvisoDto(
    Guid IdAviso,
    RolColaborador? RolDestino,
    Guid? IdColaboradorDestino,
    string? Agencia,
    string Contenido,
    EstadoAviso Estado,
    DateTimeOffset CreadoEn,
    DateTimeOffset? LeidoEn
)
{
    public static AvisoDto De(Aviso a, DateTimeOffset? leidoEn)
    {
        ArgumentNullException.ThrowIfNull(a);
        return new(a.Id, a.RolDestino, a.IdColaborador, a.Agencia, a.Contenido, a.Estado, a.CreadoEn, leidoEn);
    }
}
