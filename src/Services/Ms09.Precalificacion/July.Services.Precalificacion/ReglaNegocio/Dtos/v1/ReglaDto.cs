using July.Services.Precalificaciones.Models;

namespace July.Services.Precalificaciones.Dtos.V1;

public sealed record ReglaDto(
    Guid IdRegla,
    string Version,
    bool Vigente,
    decimal PorcentajeMaximoCuota,
    int EdadMinima,
    int EdadMaxima,
    decimal UmbralRevision,
    DateTimeOffset PublicadoEn
)
{
    public static ReglaDto De(ReglaNegocio r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new(
            r.IdRegla,
            r.Version,
            r.Vigente,
            r.PorcentajeMaximoCuota,
            r.EdadMinima,
            r.EdadMaxima,
            r.UmbralRevision,
            r.PublicadoEn
        );
    }
}
