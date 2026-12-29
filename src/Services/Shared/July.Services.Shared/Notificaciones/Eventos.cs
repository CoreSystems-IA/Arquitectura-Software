using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Notificaciones;

// Eventos de MS-13 (src/Contracts/asyncapi/ms13-notificaciones). Sin el contenido del aviso.

/// <summary>El servicio de notificaciones aceptó el aviso.</summary>
public sealed record NotificacionEnviada(
    Guid IdAviso,
    RolColaborador? RolDestino,
    Guid? IdColaboradorDestino,
    string? Agencia,
    int Intentos
) : IntegrationEvent
{
    public const string Clave = "ms13.notificacion-enviada";

    public override string ClaveEnrutamiento => Clave;
}

/// <summary>Se agotaron los intentos. El aviso sigue visible en el panel.</summary>
public sealed record NotificacionFallida(
    Guid IdAviso,
    RolColaborador? RolDestino,
    Guid? IdColaboradorDestino,
    string? Agencia,
    int Intentos
) : IntegrationEvent
{
    public const string Clave = "ms13.notificacion-fallida";

    public override string ClaveEnrutamiento => Clave;
}
