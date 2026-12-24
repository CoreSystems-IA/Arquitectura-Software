using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Catalogo.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Catalogo.Features.PublicarLinea.V1;

public static class PublicarLineaEndpoint
{
    public static RouteHandlerBuilder MapPublicarLinea(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/lineas-credito",
                async (
                    PublicarLineaPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<PublicarLineaComando, LineaDto> manejador,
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
            .Validar<PublicarLineaPeticion>("MS08");
}
