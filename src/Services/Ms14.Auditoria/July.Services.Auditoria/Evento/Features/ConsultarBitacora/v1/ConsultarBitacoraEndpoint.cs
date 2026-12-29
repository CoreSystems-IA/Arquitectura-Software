using July.BuildingBlocks.Core.Cqrs;
using July.Services.Auditoria.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Auditoria.Features.ConsultarBitacora.V1;

public static class ConsultarBitacoraEndpoint
{
    public static RouteHandlerBuilder MapConsultarBitacora(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/bitacora",
            async (
                string? entidad,
                string? id,
                string? desde,
                string? hasta,
                string? despuesDe,
                IQueryHandler<ConsultarBitacoraConsulta, PaginaBitacoraDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                var errores = new Dictionary<string, string[]>();
                var idEntidad = Parametros.Identificador(id, "id", errores);
                var rango = Parametros.Rango(desde, hasta, errores);
                var cursor = 0L;
                if (despuesDe is not null && (!long.TryParse(despuesDe, out cursor) || cursor < 0))
                {
                    errores["despuesDe"] = ["Es la secuencia de la última fila recibida."];
                }

                if (errores.Count > 0)
                {
                    return Parametros.Invalida(errores);
                }

                var filtro = new Contracts.FiltroBitacora(entidad, idEntidad, rango.Desde, rango.Hasta, cursor);
                return (await manejador.HandleAsync(new(filtro), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
