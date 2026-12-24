using July.Services.Conversaciones.Models;

namespace July.Services.Conversaciones.Dtos.V1;

public sealed record ParametroDto(
    Guid IdParametro,
    string Clave,
    string Valor,
    string Version,
    bool Vigente,
    Guid PublicadoPor,
    DateTimeOffset PublicadoEn,
    Guid? AprobadoPor
)
{
    public static ParametroDto De(Parametro p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new(p.IdParametro, p.Clave, p.Valor, p.Version, p.Vigente, p.PublicadoPor, p.PublicadoEn, p.AprobadoPor);
    }
}

public sealed record ParametroConsultaDto(ParametroDto? Vigente, IReadOnlyList<ParametroDto> Pendientes);
