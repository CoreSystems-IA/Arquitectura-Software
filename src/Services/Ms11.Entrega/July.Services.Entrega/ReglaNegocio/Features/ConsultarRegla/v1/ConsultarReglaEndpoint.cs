using July.BuildingBlocks.Core.Cqrs;
using July.Services.Entrega.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Entrega.Features.ConsultarRegla.V1;

public static class ConsultarReglaEndpoint
{
    public static RouteHandlerBuilder MapConsultarReglaVigente(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/reglas-prioridad/vigente",
            async (IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
