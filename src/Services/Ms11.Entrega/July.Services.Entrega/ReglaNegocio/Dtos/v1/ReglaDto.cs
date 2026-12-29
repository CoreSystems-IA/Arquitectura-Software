using July.Services.Entrega.Models;

namespace July.Services.Entrega.Dtos.V1;

public sealed record ReglaDto(
    Guid IdRegla,
    string Version,
    bool Vigente,
    IReadOnlyDictionary<string, string> Parametros,
    DateTimeOffset PublicadoEn
)
{
    public static ReglaDto De(ReglaNegocio r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new(r.IdRegla, r.Version, r.Vigente, r.Parametros, r.PublicadoEn);
    }
}
