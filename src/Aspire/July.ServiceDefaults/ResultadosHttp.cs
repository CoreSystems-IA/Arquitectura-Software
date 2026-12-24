using July.BuildingBlocks.Core.Results;
using Microsoft.AspNetCore.Http;

namespace Microsoft.Extensions.Hosting;

/// <summary>Traduce un <see cref="Result{T}"/> a HTTP con el esquema <c>Problema</c> de <c>comun/errores.yaml</c>.</summary>
public static class ResultadosHttp
{
    public static IResult AHttp<T>(this Result<T> resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        return resultado.Exito ? Results.Ok(resultado.Valor) : Problema(resultado.Error);
    }

    public static IResult Problema(Error error, IReadOnlyDictionary<string, string[]>? errores = null)
    {
        ArgumentNullException.ThrowIfNull(error);
        var extensiones = new Dictionary<string, object?> { ["codigo"] = error.Codigo };
        if (errores is not null)
        {
            extensiones["errores"] = errores;
        }

        return Results.Problem(
            type: $"https://july.coopjulianlorente.ec/errores/{error.Codigo}",
            title: error.Mensaje,
            statusCode: (int)error.Tipo,
            extensions: extensiones
        );
    }
}
