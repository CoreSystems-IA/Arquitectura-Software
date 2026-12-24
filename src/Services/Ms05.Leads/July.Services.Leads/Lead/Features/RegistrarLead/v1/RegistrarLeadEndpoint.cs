using July.BuildingBlocks.Core.Cqrs;
using July.Services.Leads.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Leads.Features.RegistrarLead.V1;

public static class RegistrarLeadEndpoint
{
    public static RouteHandlerBuilder MapRegistrarLead(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/leads",
                async (
                    RegistrarLeadComando comando,
                    ICommandHandler<RegistrarLeadComando, LeadDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<RegistrarLeadComando>("MS05");
}
