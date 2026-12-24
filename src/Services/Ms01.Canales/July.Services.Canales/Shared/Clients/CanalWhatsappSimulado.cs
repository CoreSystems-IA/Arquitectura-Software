using July.Services.Canales.Contracts;
using Microsoft.Extensions.Logging;

namespace July.Services.Canales.Shared.Clients;

/// <summary>Sin llamadas externas. Registra solo el identificador: ni teléfono ni contenido.</summary>
public sealed partial class CanalWhatsappSimulado(ILogger<CanalWhatsappSimulado> registro) : ICanalWhatsapp
{
    public Task EnviarAsync(string telefono, MensajeSalida mensaje, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        Enviado(registro, mensaje.IdMensaje);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "WhatsApp simulado: enviado el mensaje {IdMensaje}.")]
    private static partial void Enviado(ILogger registro, Guid idMensaje);
}
