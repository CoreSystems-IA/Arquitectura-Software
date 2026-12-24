using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.ConfirmarSolicitud.V1;

public static class ConfirmarSolicitudEndpoint
{
    public static RouteHandlerBuilder MapConfirmarSolicitud(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/solicitudes/{id:guid}/confirmacion",
            async (
                Guid id,
                ICommandHandler<ConfirmarSolicitudComando, SolicitudDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
