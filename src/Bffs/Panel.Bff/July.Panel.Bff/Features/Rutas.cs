using July.BuildingBlocks.Core.Results;
using July.Panel.Bff.Clients;

namespace July.Panel.Bff.Features;

/// <summary>Lo común de leer y escribir a través del BFF.</summary>
internal static class Rutas
{
    public static readonly Error NoDisponible = Error.NoDisponible(
        "BFF.NO_DISPONIBLE",
        "El servicio no responde; vuelve a intentarlo."
    );

    public static string? Autorizacion(this HttpContext http) => http.Request.Headers.Authorization;

    // «.» y «..» cambiarían de ruta en el servicio.
    public static bool Segmento(string? valor) => valor is { Length: > 0 } and not "." and not "..";

    /// <summary>Un 4xx del servicio se conserva; si no respondió o falló, 503.</summary>
    public static IResult Fallo(Respuesta r)
    {
        if (r.Caido || r.Ok)
        {
            return ResultadosHttp.Problema(NoDisponible);
        }

        return r.Cuerpo is null
            ? Results.StatusCode(r.Estado)
            : Results.Json(r.Cuerpo, contentType: "application/problem+json", statusCode: r.Estado);
    }
}
