using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Shared.Conversaciones;

// Eventos de MS-02 (src/Contracts/asyncapi/ms02-conversacion). Sin el contenido de los mensajes.
public sealed record ConversacionIniciada(Guid IdConversacion, Guid IdProspecto, TipoCanal Canal) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms02.conversacion-iniciada";
}

public sealed record ValorPublicado(
    Guid IdParametro,
    string Clave,
    string Valor,
    string Version,
    Guid PublicadoPor,
    Guid AprobadoPor
) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms02.valor-publicado";
}

public sealed record ConversacionDerivada(Guid IdConversacion, Guid IdProspecto, TipoCanal Canal) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms02.conversacion-derivada";
}

public sealed record ConversacionAbandonada(Guid IdConversacion, Guid IdProspecto, TipoCanal Canal, string UltimoPaso)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms02.conversacion-abandonada";
}

public sealed record ConversacionRetomada(Guid IdConversacion, Guid IdProspecto, TipoCanal Canal, string UltimoPaso)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms02.conversacion-retomada";
}
