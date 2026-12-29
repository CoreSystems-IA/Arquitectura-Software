using July.BuildingBlocks.Core.Cqrs;
using July.Services.Auditoria.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Auditoria.Features.ConsultarEmbudo.V1;

public static class ConsultarEmbudoEndpoint
{
    public static RouteHandlerBuilder MapConsultarEmbudo(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/embudo",
            async (
                string? desde,
                string? hasta,
                IQueryHandler<ConsultarEmbudoConsulta, EmbudoDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                var errores = new Dictionary<string, string[]>();
                var rango = Parametros.Rango(desde, hasta, errores);
                if (errores.Count > 0)
                {
                    return Parametros.Invalida(errores);
                }

                var consulta = new ConsultarEmbudoConsulta(rango.Desde, rango.Hasta);
                return (await manejador.HandleAsync(consulta, cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
