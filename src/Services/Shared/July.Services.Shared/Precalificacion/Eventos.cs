using System.Text.Json.Serialization;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Precalificacion;

// Eventos de MS-09 (src/Contracts/asyncapi/ms09-precalificacion). Sin datos personales.

/// <summary>
/// Los campos opcionales llegaron con MS-09: MS-05 no los usa y un mensaje anterior, sin ellos, se sigue
/// leyendo.
/// </summary>
public sealed record PrecalificacionEmitida(
    Guid IdLead,
    Guid IdSolicitud,
    // Sin esto, un mensaje sin resultado se leería como APTO.
    [property: JsonRequired] ResultadoPrecalificacion Resultado,
    string VersionReglas
) : IntegrationEvent
{
    public const string Clave = "ms09.precalificacion-emitida";

    public Guid? IdSimulacion { get; init; }

    public Guid? IdRegla { get; init; }

    public decimal? CapacidadPago { get; init; }

    public bool? ResultadoCondicionado { get; init; }

    public IReadOnlyList<string>? Factores { get; init; }

    public string? NumeroCasoRevision { get; init; }

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>Un resultado A_REVISAR abrió un caso para el Comité de crédito.</summary>
public sealed record CasoRevisionAbierto(Guid IdSolicitud, Guid IdLead, string NumeroCaso) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms09.caso-revision-abierto";
}
