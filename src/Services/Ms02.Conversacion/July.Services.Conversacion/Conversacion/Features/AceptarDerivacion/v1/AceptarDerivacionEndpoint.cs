using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.AceptarDerivacion.V1;

public static class AceptarDerivacionEndpoint
{
    public static RouteHandlerBuilder MapAceptarDerivacion(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/conversaciones/{id:guid}/aceptacion",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                ICommandHandler<AceptarDerivacionComando, ConversacionDto> manejador,
                CancellationToken cancelacion
            ) =>
                (
                    await manejador.HandleAsync(new(id, usuario.IdColaborador()), cancelacion).ConfigureAwait(false)
                ).AHttp()
        );
}
