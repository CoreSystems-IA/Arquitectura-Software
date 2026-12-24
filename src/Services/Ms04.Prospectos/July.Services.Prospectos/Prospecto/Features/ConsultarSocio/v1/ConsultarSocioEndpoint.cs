using July.BuildingBlocks.Core.Cqrs;
using July.Services.Prospectos.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Prospectos.Features.ConsultarSocio.V1;

public static class ConsultarSocioEndpoint
{
    public static RouteHandlerBuilder MapConsultarSocio(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/prospectos/{id:guid}/consulta-socio",
            async (
                Guid id,
                ICommandHandler<ConsultarSocioComando, SocioDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
