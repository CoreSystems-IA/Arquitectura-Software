using July.BuildingBlocks.Core.Cqrs;
using July.Services.Canales.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Canales.Features.AbrirSesion.V1;

public static class AbrirSesionEndpoint
{
    public static RouteHandlerBuilder MapAbrirSesion(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/canales/web/sesiones",
                async (
                    AbrirSesionComando comando,
                    ICommandHandler<AbrirSesionComando, SesionDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<AbrirSesionComando>("MS01");
}
