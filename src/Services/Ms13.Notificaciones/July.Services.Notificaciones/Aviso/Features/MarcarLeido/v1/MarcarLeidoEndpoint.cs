using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Notificaciones.Dtos.V1;
using July.Services.Notificaciones.Features.ConsultarAvisos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Notificaciones.Features.MarcarLeido.V1;

public static class MarcarLeidoEndpoint
{
    public static RouteHandlerBuilder MapMarcarLeido(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/avisos/{id:guid}/lectura",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                ICommandHandler<MarcarLeidoComando, AvisoDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id, usuario.ALector()), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
