using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.IniciarSolicitud.V1;

public static class IniciarSolicitudEndpoint
{
    public static RouteHandlerBuilder MapIniciarSolicitud(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/solicitudes",
                async (
                    IniciarSolicitudComando comando,
                    ICommandHandler<IniciarSolicitudComando, SolicitudDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<IniciarSolicitudComando>("MS06");
}
