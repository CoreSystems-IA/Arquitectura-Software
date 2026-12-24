using July.BuildingBlocks.Core.Cqrs;
using July.Services.Leads.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Leads.Features.IniciarCaptura.V1;

public static class IniciarCapturaEndpoint
{
    public static RouteHandlerBuilder MapIniciarCaptura(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/leads/{id:guid}/captura",
            async (Guid id, ICommandHandler<IniciarCapturaComando, LeadDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
