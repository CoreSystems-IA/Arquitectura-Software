using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.RechazarCambio.V1;

public static class RechazarCambioEndpoint
{
    public static RouteHandlerBuilder MapRechazarCambio(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/parametros/{id:guid}/rechazo",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                ICommandHandler<RechazarCambioComando, ParametroDto> manejador,
                CancellationToken cancelacion
            ) =>
                (
                    await manejador.HandleAsync(new(id, usuario.IdColaborador()), cancelacion).ConfigureAwait(false)
                ).AHttp()
        );
}
