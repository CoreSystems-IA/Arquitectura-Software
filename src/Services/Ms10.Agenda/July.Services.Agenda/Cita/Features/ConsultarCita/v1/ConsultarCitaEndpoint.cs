using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ConsultarCita.V1;

public static class ConsultarCitaEndpoint
{
    public static RouteHandlerBuilder MapConsultarCita(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/citas/{id:guid}",
            async (Guid id, IQueryHandler<ObtenerCitaConsulta, CitaDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
