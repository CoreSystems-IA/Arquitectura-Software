using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.PublicarPlantilla.V1;

public static class PublicarPlantillaEndpoint
{
    public static RouteHandlerBuilder MapPublicarPlantilla(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/plantillas",
                async (
                    PublicarPlantillaPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<PublicarPlantillaComando, PlantillaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(new(peticion, usuario.IdColaborador()), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<PublicarPlantillaPeticion>("MS02");
}
