using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Precalificaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Precalificaciones.Features.PublicarRegla.V1;

public static class PublicarReglaEndpoint
{
    public static RouteHandlerBuilder MapPublicarRegla(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/reglas-precalificacion",
                async (
                    PublicarReglaPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<PublicarReglaComando, ReglaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    // El sub del JWT interno: nunca llega en el cuerpo.
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var colaborador);
                    return (
                        await manejador.HandleAsync(new(peticion, colaborador), cancelacion).ConfigureAwait(false)
                    ).AHttp();
                }
            )
            .Validar<PublicarReglaPeticion>("MS09");
}
