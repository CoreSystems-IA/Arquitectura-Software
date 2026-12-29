using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.ListarConversaciones.V1;

public static class ListarConversacionesEndpoint
{
    public static RouteHandlerBuilder MapListarConversaciones(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/conversaciones",
            async (
                ClaimsPrincipal usuario,
                IQueryHandler<ListarConversacionesConsulta, IReadOnlyList<ConversacionResumenDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                // El asesor es el «sub» del JWT.
                _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                return (await manejador.HandleAsync(new(asesor), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
