using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.ObtenerPlantillasVigentes.V1;

public static class ObtenerPlantillasVigentesEndpoint
{
    public static RouteHandlerBuilder MapObtenerPlantillasVigentes(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/plantillas/vigentes",
            async (
                IQueryHandler<ObtenerPlantillasVigentesConsulta, IReadOnlyList<PlantillaDto>> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
