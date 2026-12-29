using System.Security.Cryptography;
using System.Text;
using July.Services.Canales.Contracts;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Features;

public static class Huella
{
    public static string De(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

public static class Campanas
{
    public const int LargoEtiqueta = 120;

    /// <summary><c>utm_campaign</c> de la URL o, si no, el identificador del anuncio; <c>null</c> es origen directo.</summary>
    public static string? Etiqueta(string? url, string? idOrigen = null)
    {
        var utm =
            Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && QueryHelpers.ParseQuery(uri.Query).TryGetValue("utm_campaign", out var valores)
                ? valores.ToString()
                : null;
        var etiqueta = string.IsNullOrWhiteSpace(utm) ? idOrigen : utm;
        if (string.IsNullOrWhiteSpace(etiqueta))
        {
            return null;
        }

        return etiqueta.Length > LargoEtiqueta ? etiqueta[..LargoEtiqueta] : etiqueta;
    }
}

/// <summary>Sección <c>Canales</c>.</summary>
public sealed class OpcionesCanales
{
    public const string Seccion = "Canales";

    /// <summary>Solo tiene efecto en Development.</summary>
    public bool OmitirFirmaWebhook { get; set; }

    /// <summary>Secreto de la app de Meta con el que se firma el webhook. Viene de Vault; nunca del repositorio.</summary>
    public string? SecretoAppWhatsapp { get; set; }

    /// <summary>Diferencia máxima, hacia atrás o hacia adelante, entre la hora del mensaje y la actual.</summary>
    public TimeSpan VentanaWebhook { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Mensajes por minuto que salen de la cola de entrada.</summary>
    public int CapacidadPorMinuto { get; set; } = 600;

    /// <summary>Minutos de espera estimada a partir de los cuales se avisa (flujo 1, paso 13d).</summary>
    public int UmbralAviso { get; set; } = 1;

    public TimeSpan VigenciaAviso { get; set; } = TimeSpan.FromHours(1);

    public TimeSpan IntervaloPublicacion { get; set; } = TimeSpan.FromSeconds(1);

    public int TamanoLote { get; set; } = 100;

    /// <summary>Tiempo sin confirmar tras el cual otra réplica toma una entrada de la cola.</summary>
    public TimeSpan InactividadReclamo { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>Flujo 1, pasos 11d a 14d. Se envía en el acto: no espera en la cola saturada.</summary>
// shortcut: sale dentro de la petición; pasarlo a segundo plano cuando el canal real añada latencia.
public sealed partial class AvisoEspera(
    IColaEntrada cola,
    IAvisosEspera avisos,
    IOptions<OpcionesCanales> opciones,
    ILogger<AvisoEspera> registro
)
{
    public async Task AvisarSiHayEsperaAsync(
        string remitente,
        Func<MensajeSalida, Task> enviar,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(enviar);
        var config = opciones.Value;
        var idMensaje = Guid.CreateVersion7();
        try
        {
            var pendientes = await cola.ContarPendientesAsync(cancelacion).ConfigureAwait(false);
            var minutos = (pendientes + config.CapacidadPorMinuto - 1) / config.CapacidadPorMinuto;
            if (
                pendientes <= config.CapacidadPorMinuto
                || minutos <= config.UmbralAviso
                || !await avisos.MarcarAsync(remitente, config.VigenciaAviso, cancelacion).ConfigureAwait(false)
            )
            {
                return;
            }

            var texto =
                $"Estamos recibiendo muchos mensajes. Te responderemos en aproximadamente {minutos} "
                + (minutos == 1 ? "minuto." : "minutos.");
            await enviar(new(idMensaje, TipoMensaje.Aviso, texto, [], [])).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // El mensaje ya está encolado: un aviso que falla no puede fallar la recepción.
            FalloAviso(registro, idMensaje, ex.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo enviar el aviso de espera {IdMensaje}: {Tipo}.")]
    private static partial void FalloAviso(ILogger registro, Guid idMensaje, string tipo);
}
