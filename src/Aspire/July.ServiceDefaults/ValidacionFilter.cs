using System.Text.Json;
using FluentValidation;
using July.BuildingBlocks.Core.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.Hosting;

/// <summary>Prefijo del código de error de un endpoint con cuerpo.</summary>
public sealed record PrefijoError(string Prefijo);

public static class ValidacionExtensions
{
    /// <summary>Añade <see cref="ValidacionFilter{T}"/> y deja el prefijo para el 400 de un cuerpo ilegible.</summary>
    public static RouteHandlerBuilder Validar<T>(this RouteHandlerBuilder endpoint, string prefijo)
        where T : class =>
        endpoint.AddEndpointFilter(new ValidacionFilter<T>(prefijo)).WithMetadata(new PrefijoError(prefijo));

    internal static Error ErrorDe(string prefijo) =>
        Error.Validacion($"{prefijo}.VALIDACION", "La petición no es válida.");
}

/// <summary>
/// Valida el cuerpo de tipo <typeparamref name="T"/> antes del caso de uso. Los mensajes de los validadores
/// no repiten el valor recibido (dato personal). <paramref name="prefijo"/> es el del servicio (<c>MS04</c>).
/// </summary>
public sealed class ValidacionFilter<T>(string prefijo) : IEndpointFilter
    where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var error = ValidacionExtensions.ErrorDe(prefijo);
        var cuerpo = context.Arguments.OfType<T>().FirstOrDefault();

        // Cuerpo «null» o vacío: el enlace ya marcó 400.
        if (cuerpo is null || context.HttpContext.Response.StatusCode == StatusCodes.Status400BadRequest)
        {
            return ResultadosHttp.Problema(error);
        }

        var validador = context.HttpContext.RequestServices.GetRequiredService<IValidator<T>>();
        var resultado = await validador.ValidateAsync(cuerpo, context.HttpContext.RequestAborted).ConfigureAwait(false);
        if (resultado.IsValid)
        {
            return await next(context).ConfigureAwait(false);
        }

        var errores = resultado
            .Errors.GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        return ResultadosHttp.Problema(error, errores);
    }
}
