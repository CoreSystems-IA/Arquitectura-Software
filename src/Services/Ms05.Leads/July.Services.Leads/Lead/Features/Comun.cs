using July.BuildingBlocks.Core.Results;

namespace July.Services.Leads.Features;

internal static class Errores
{
    public static readonly Error NoEncontrado = Error.NoEncontrado("MS05.LEAD_NO_ENCONTRADO", "El lead no existe.");

    public static readonly Error Cambio = Error.Conflicto(
        "MS05.LEAD_CAMBIO",
        "El lead cambió mientras se guardaba; vuelva a intentarlo."
    );
}
