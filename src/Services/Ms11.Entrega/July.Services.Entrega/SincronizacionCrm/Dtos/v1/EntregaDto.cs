using July.Services.Entrega.Models;

namespace July.Services.Entrega.Dtos.V1;

public sealed record EntregaDto(
    Guid IdLead,
    string Estado,
    string? IdCrm,
    int Intentos,
    DateTimeOffset? ProximoIntento,
    DateTimeOffset? SincronizadoEn
)
{
    public static EntregaDto De(SincronizacionCrm s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(
            s.IdLead,
            July.Services.Shared.Enumeraciones.ValorCls.De(s.Estado),
            s.IdCrm ?? s.IdCrmCompartido,
            s.Intentos,
            s.ProximoIntento,
            s.SincronizadoEn
        );
    }
}
