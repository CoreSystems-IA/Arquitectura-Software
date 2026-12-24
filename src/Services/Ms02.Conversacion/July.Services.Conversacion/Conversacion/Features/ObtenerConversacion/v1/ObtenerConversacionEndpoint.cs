using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.ObtenerConversacion.V1;

public static class ObtenerConversacionEndpoint
{
    public static RouteHandlerBuilder MapObtenerConversacion(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/conversaciones/{id:guid}",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                IQueryHandler<ObtenerConversacionConsulta, ConversacionDto> manejador,
                CancellationToken cancelacion
            ) =>
                (
                    await manejador.HandleAsync(new(id, usuario.IdColaborador()), cancelacion).ConfigureAwait(false)
                ).AHttp()
        );
}
