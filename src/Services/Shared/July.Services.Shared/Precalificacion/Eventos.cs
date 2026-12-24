using System.Text.Json.Serialization;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Precalificacion;

/// <summary>Propuesta: MS-09 aún no existe (src/Contracts/asyncapi/ms09-precalificacion).</summary>
public sealed record PrecalificacionEmitida(
    Guid IdLead,
    Guid IdSolicitud,
    // Sin esto, un mensaje sin resultado se leería como APTO.
    [property: JsonRequired] ResultadoPrecalificacion Resultado,
    string VersionReglas
) : IntegrationEvent
{
    public const string Clave = "ms09.precalificacion-emitida";

    public override string ClaveEnrutamiento => Clave;
}
