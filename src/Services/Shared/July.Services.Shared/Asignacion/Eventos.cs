using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Asignacion;

/// <summary>MS-12 lo publica cuando el asesor acepta el lead (CU-08 flujo 3, paso 19).</summary>
public sealed record AsignacionAceptada(Guid IdLead, Guid IdConversacion, Guid IdAsesor) : IntegrationEvent
{
    public const string Clave = "ms12.asignacion-aceptada";

    /// <summary>La asignación que se acepta: MS-05 la registra si la aceptación llega antes.</summary>
    public DateTimeOffset? FechaAsignacion { get; init; }

    public Guid? IdRegla { get; init; }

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

/// <summary>El asesor dejó vencer el plazo de atención (paso 18d).</summary>
public sealed record PlazoAtencionVencido(Guid IdLead, Guid IdAsesor, DateTimeOffset VenceEn) : IntegrationEvent
{
    public const string Clave = "ms12.plazo-atencion-vencido";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>MS-12 pide reenviar la plantilla: el intento número <c>Intento</c> (pasos 33e a 35e).</summary>
public sealed record ReactivacionSolicitada(
    Guid IdLead,
    Guid IdConversacion,
    Guid IdCita,
    int Intento,
    DateTimeOffset FechaHora,
    string Agencia
) : IntegrationEvent
{
    public const string Clave = "ms12.reactivacion-solicitada";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>No quedan intentos (A6): MS-11 prioriza el lead como frío.</summary>
public sealed record ReactivacionesAgotadas(Guid IdLead, Guid? IdAsesor) : IntegrationEvent
{
    public const string Clave = "ms12.reactivaciones-agotadas";

    public override string ClaveEnrutamiento => Clave;
}
