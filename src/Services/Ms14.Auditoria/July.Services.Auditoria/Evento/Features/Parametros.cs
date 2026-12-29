using System.Globalization;
using July.BuildingBlocks.Core.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace July.Services.Auditoria.Features;

/// <summary>Lectura de los parámetros de consulta, para responder siempre con el esquema de error común.</summary>
internal static class Parametros
{
    public static Guid? Identificador(string? texto, string nombre, Dictionary<string, string[]> errores)
    {
        if (texto is null)
        {
            return null;
        }

        if (Guid.TryParse(texto, out var id))
        {
            return id;
        }

        errores[nombre] = ["No es un identificador."];
        return null;
    }

    /// <summary>Sin zona se toma UTC.</summary>
    public static (DateTimeOffset? Desde, DateTimeOffset? Hasta) Rango(
        string? desde,
        string? hasta,
        Dictionary<string, string[]> errores
    )
    {
        var rango = (Desde: Fecha(desde, "desde", errores), Hasta: Fecha(hasta, "hasta", errores));
        if (rango.Desde > rango.Hasta)
        {
            errores["hasta"] = ["No puede ser anterior a 'desde'."];
        }

        return rango;
    }

    public static IResult Invalida(Dictionary<string, string[]> errores) =>
        ResultadosHttp.Problema(Error.Validacion("MS14.VALIDACION", "La petición no es válida."), errores);

    private static DateTimeOffset? Fecha(string? texto, string nombre, Dictionary<string, string[]> errores)
    {
        if (texto is null)
        {
            return null;
        }

        if (
            DateTimeOffset.TryParse(
                texto,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var fecha
            )
        )
        {
            return fecha;
        }

        errores[nombre] = ["No es una fecha ISO 8601."];
        return null;
    }
}
