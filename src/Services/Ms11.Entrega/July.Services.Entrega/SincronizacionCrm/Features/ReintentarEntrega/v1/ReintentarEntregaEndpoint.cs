using July.BuildingBlocks.Core.Cqrs;
using July.Services.Entrega.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Entrega.Features.ReintentarEntrega.V1;

public static class ReintentarEntregaEndpoint
{
    public static RouteHandlerBuilder MapReintentarEntrega(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/entregas/{idLead:guid}/reintento",
            async (
                Guid idLead,
                ICommandHandler<ReintentarEntregaComando, EntregaDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(idLead), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
