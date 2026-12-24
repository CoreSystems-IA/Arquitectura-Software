using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.ElegirSimulacion.V1;

public static class ElegirSimulacionEndpoint
{
    public static RouteHandlerBuilder MapElegirSimulacion(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/solicitudes/{id:guid}/simulacion-elegida",
                async (
                    Guid id,
                    [FromBody] ElegirSimulacionPeticion peticion,
                    ICommandHandler<ElegirSimulacionComando, SolicitudDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(new(id, peticion.IdSimulacion!.Value), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<ElegirSimulacionPeticion>("MS06");
}
