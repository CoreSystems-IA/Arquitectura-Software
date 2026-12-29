using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Notificaciones;

/// <summary>Comando hacia MS-13: avisa a un rol o a un colaborador. <c>Contenido</c> nunca lleva datos personales.</summary>
public sealed record EnviarAviso : IntegrationEvent
{
    public RolColaborador? RolDestino { get; init; }

    public Guid? IdColaboradorDestino { get; init; }

    /// <summary>Solo con el rol AGENCIA: la ve esa agencia. Sin ella, todas.</summary>
    public string? Agencia { get; init; }

    public required string Contenido { get; init; }

    public override string ClaveEnrutamiento => "ms13.enviar-aviso";
}
