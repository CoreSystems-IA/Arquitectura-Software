using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Asignacion;

/// <summary>Propuesta: MS-12 lo publica cuando el asesor acepta el lead (CU-08 flujo 3, paso 19).</summary>
public sealed record AsignacionAceptada(Guid IdLead, Guid IdConversacion, Guid IdAsesor) : IntegrationEvent
{
    public const string Clave = "ms12.asignacion-aceptada";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>MS-12 asignó o reasignó el lead (pasos 15 y 19d).</summary>
public sealed record AsesorAsignado(
    Guid IdLead,
    Guid IdAsesor,
    Guid IdRegla,
    DateTimeOffset FechaAsignacion,
    DateTimeOffset VenceEn
) : IntegrationEvent
{
    public const string Clave = "ms12.asesor-asignado";

    public override string ClaveEnrutamiento => Clave;
}
