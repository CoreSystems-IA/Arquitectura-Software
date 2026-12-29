using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Asignacion.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.AceptarAsignacion.V1;

public static class AceptarAsignacionEndpoint
{
    public static RouteHandlerBuilder MapAceptarAsignacion(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/asignaciones/{idLead:guid}/aceptacion",
            async (
                Guid idLead,
                ClaimsPrincipal usuario,
                ICommandHandler<AceptarAsignacionComando, AsignacionDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                return (await manejador.HandleAsync(new(idLead, asesor), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
