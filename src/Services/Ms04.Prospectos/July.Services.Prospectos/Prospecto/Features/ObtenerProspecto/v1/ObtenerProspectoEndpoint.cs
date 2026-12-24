using July.BuildingBlocks.Core.Cqrs;
using July.Services.Prospectos.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Prospectos.Features.ObtenerProspecto.V1;

public static class ObtenerProspectoEndpoint
{
    public static RouteHandlerBuilder MapObtenerProspecto(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/prospectos/{id:guid}",
            async (
                Guid id,
                IQueryHandler<ObtenerProspectoConsulta, ProspectoDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
