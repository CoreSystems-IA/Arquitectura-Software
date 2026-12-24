using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.ConsultarParametro.V1;

public static class ConsultarParametroEndpoint
{
    public static RouteHandlerBuilder MapConsultarParametro(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/parametros/{clave}",
            async (
                string clave,
                IQueryHandler<ConsultarParametroConsulta, ParametroConsultaDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(clave), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
