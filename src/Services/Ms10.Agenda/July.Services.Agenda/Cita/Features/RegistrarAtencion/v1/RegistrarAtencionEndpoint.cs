using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Agenda.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.RegistrarAtencion.V1;

public static class RegistrarAtencionEndpoint
{
    public static RouteHandlerBuilder MapRegistrarAtencion(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/citas/{id:guid}/atencion",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                ICommandHandler<RegistrarAtencionComando, CitaDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var colaborador);
                var agencia = usuario.FindFirst(ClaimsJuly.Agencia)?.Value;
                return (
                    await manejador.HandleAsync(new(id, agencia, colaborador), cancelacion).ConfigureAwait(false)
                ).AHttp();
            }
        );
}
