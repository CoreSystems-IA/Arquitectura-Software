using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Catalogo;

/// <summary>Versión nueva vigente de una línea (src/Contracts/asyncapi/ms08-catalogo).</summary>
public sealed record CatalogoPublicado(string Codigo, Guid IdLineaVersion, string Version, decimal Tasa)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms08.catalogo-publicado";
}
