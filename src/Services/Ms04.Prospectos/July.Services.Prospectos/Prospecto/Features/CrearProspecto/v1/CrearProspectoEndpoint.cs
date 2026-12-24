using July.BuildingBlocks.Core.Cqrs;
using July.Services.Prospectos.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Prospectos.Features.CrearProspecto.V1;

public static class CrearProspectoEndpoint
{
    public static RouteHandlerBuilder MapCrearProspecto(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/prospectos",
                async (
                    CrearProspectoComando comando,
                    ICommandHandler<CrearProspectoComando, ProspectoDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<CrearProspectoComando>("MS04");
}
