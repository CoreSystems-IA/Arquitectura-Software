using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Notificaciones.Features.ConsultarAvisos.V1;

public static class ConsultarAvisosEndpoint
{
    public static RouteHandlerBuilder MapConsultarAvisos(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/avisos",
            async (
                bool? soloNoLeidos,
                DateTimeOffset? antesDe,
                ClaimsPrincipal usuario,
                IQueryHandler<ListarAvisosConsulta, IReadOnlyList<AvisoDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                if (usuario.ALector() is not { } lector)
                {
                    return Result.Ok<IReadOnlyList<AvisoDto>>([]).AHttp();
                }

                var consulta = new ListarAvisosConsulta(lector, soloNoLeidos ?? false, antesDe);
                return (await manejador.HandleAsync(consulta, cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
