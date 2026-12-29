using July.BuildingBlocks.Core.Cqrs;
using July.Services.Auditoria.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Auditoria.Features.ConsultarRecorrido.V1;

public static class ConsultarRecorridoEndpoint
{
    public static RouteHandlerBuilder MapConsultarRecorrido(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/leads/{id:guid}/recorrido",
            async (
                Guid id,
                IQueryHandler<ConsultarRecorridoConsulta, IReadOnlyList<EventoDto>> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
