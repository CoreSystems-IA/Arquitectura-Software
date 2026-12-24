using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Comprension;

// Eventos de MS-03 (src/Contracts/asyncapi/ms03-comprension). Sin el texto, el monto ni el destino.
public sealed record IntencionDetectada(Guid IdConversacion, Intencion Intencion, string? LineaCodigo)
    : IntegrationEvent
{
    public const string Clave = "ms03.intencion-detectada";

    public override string ClaveEnrutamiento => Clave;
}
