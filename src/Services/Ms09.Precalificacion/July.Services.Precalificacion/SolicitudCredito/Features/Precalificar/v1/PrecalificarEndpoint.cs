using July.BuildingBlocks.Core.Cqrs;
using July.Services.Precalificaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Precalificaciones.Features.Precalificar.V1;

public static class PrecalificarEndpoint
{
    public static RouteHandlerBuilder MapPrecalificar(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/precalificaciones",
                async (
                    PrecalificarPeticion peticion,
                    ICommandHandler<PrecalificarComando, PrecalificacionDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador.HandleAsync(new(peticion.IdSolicitud!.Value), cancelacion).ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<PrecalificarPeticion>("MS09");
}
