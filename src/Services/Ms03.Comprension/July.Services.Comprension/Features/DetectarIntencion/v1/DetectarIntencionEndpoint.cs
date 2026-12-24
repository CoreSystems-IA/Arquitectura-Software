using July.BuildingBlocks.Core.Cqrs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Comprension.Features.DetectarIntencion.V1;

public static class DetectarIntencionEndpoint
{
    public static RouteHandlerBuilder MapDetectarIntencion(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/intenciones",
                async (
                    DetectarIntencionComando comando,
                    ICommandHandler<DetectarIntencionComando, IntencionDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<DetectarIntencionComando>("MS03");
}
