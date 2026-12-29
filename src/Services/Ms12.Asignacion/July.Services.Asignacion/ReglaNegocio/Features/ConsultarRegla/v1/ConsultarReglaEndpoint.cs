using July.BuildingBlocks.Core.Cqrs;
using July.Services.Asignacion.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.ConsultarRegla.V1;

public static class ConsultarReglaEndpoint
{
    public static RouteHandlerBuilder MapConsultarReglaVigente(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/reglas-enrutamiento/vigente",
            async (IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
