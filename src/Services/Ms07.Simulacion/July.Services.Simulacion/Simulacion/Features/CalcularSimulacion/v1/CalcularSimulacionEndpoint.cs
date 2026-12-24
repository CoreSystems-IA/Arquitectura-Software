using July.BuildingBlocks.Core.Cqrs;
using July.Services.Simulaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Simulaciones.Features.CalcularSimulacion.V1;

public static class CalcularSimulacionEndpoint
{
    public static RouteHandlerBuilder MapCalcularSimulacion(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/simulaciones",
                async (
                    CalcularSimulacionComando comando,
                    ICommandHandler<CalcularSimulacionComando, SimulacionDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<CalcularSimulacionComando>("MS07");
}
