using July.BuildingBlocks.Core.Results;
using Microsoft.Extensions.Logging;

namespace July.Services.Prospectos.Features;

internal static class Errores
{
    public static readonly Error NoEncontrado = Error.NoEncontrado(
        "MS04.PROSPECTO_NO_ENCONTRADO",
        "El prospecto no existe."
    );

    public static readonly Error SinConsentimiento = Error.Conflicto(
        "MS04.SIN_CONSENTIMIENTO",
        "El prospecto no ha aceptado el aviso de privacidad."
    );

    public static readonly Error CedulaNoValida = Error.Validacion("MS04.CEDULA_NO_VALIDA", "La cédula no es válida.");

    public static readonly Error CoreNoDisponible = Error.Externo(
        "MS04.CORE_NO_DISPONIBLE",
        "El sistema core no respondió."
    );

    public static readonly Error TelefonoDelCanal = Error.Validacion(
        "MS04.TELEFONO_DEL_CANAL",
        "El teléfono de un prospecto de WhatsApp es el del canal."
    );
}

/// <summary>Llamadas al sistema core con tiempo máximo.</summary>
internal static partial class LlamadaCore
{
    /// <summary>Si el core tarda más del máximo o falla, no hay respuesta. La cancelación de quien llama sí se propaga.</summary>
    public static async Task<(bool Respondio, T? Valor)> IntentarAsync<T>(
        Func<CancellationToken, Task<T>> llamada,
        TimeSpan maximo,
        ILogger registro,
        CancellationToken cancelacion
    )
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        limite.CancelAfter(maximo);
        try
        {
            return (true, await llamada(limite.Token).WaitAsync(limite.Token).ConfigureAwait(false));
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // Solo el tipo: el mensaje de la excepción puede traer datos personales.
            Fallo(registro, ex.GetType().Name);
            return (false, default);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "El sistema core no respondió ({Tipo}).")]
    private static partial void Fallo(ILogger registro, string tipo);
}
