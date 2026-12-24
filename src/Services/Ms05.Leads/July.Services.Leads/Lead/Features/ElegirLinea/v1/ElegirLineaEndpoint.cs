using July.BuildingBlocks.Core.Cqrs;
using July.Services.Leads.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Leads.Features.ElegirLinea.V1;

public static class ElegirLineaEndpoint
{
    public static RouteHandlerBuilder MapElegirLinea(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/leads/{id:guid}/linea",
                async (
                    Guid id,
                    [FromBody] ElegirLineaPeticion peticion,
                    ICommandHandler<ElegirLineaComando, LeadDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(new(id, peticion.Linea!), cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<ElegirLineaPeticion>("MS05");
}
