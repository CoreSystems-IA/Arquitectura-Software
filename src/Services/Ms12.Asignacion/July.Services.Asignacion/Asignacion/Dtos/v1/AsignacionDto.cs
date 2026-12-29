using July.Services.Asignacion.Models;

namespace July.Services.Asignacion.Dtos.V1;

public sealed record AsignacionDto(
    Guid IdLead,
    string? Linea,
    string? Agencia,
    EstadoAsignacion Estado,
    Guid? IdAsesor,
    DateTimeOffset? FechaAsignacion,
    DateTimeOffset? VenceEn,
    DateTimeOffset CreadaEn
)
{
    public static AsignacionDto De(Models.Asignacion a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return new(a.IdLead, a.Linea, a.Agencia, a.Estado, a.IdAsesor, a.FechaAsignacion, a.VenceEn, a.CreadaEn);
    }
}
