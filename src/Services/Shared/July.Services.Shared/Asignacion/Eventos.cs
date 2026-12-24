using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Asignacion;

/// <summary>Propuesta: MS-12 lo publica cuando el asesor acepta el lead (CU-08 flujo 3, paso 19).</summary>
public sealed record AsignacionAceptada(Guid IdLead, Guid IdConversacion, Guid IdAsesor) : IntegrationEvent
{
    public const string Clave = "ms12.asignacion-aceptada";

    public override string ClaveEnrutamiento => Clave;
}
