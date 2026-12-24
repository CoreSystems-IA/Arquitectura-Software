using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.CambiarLinea.V1;

public static class CambiarLineaEndpoint
{
    public static RouteHandlerBuilder MapCambiarLinea(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/solicitudes/{id:guid}/linea",
                async (
                    Guid id,
                    [FromBody] CambiarLineaPeticion peticion,
                    ICommandHandler<CambiarLineaComando, CambioLineaDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(new(id, peticion.Linea!), cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<CambiarLineaPeticion>("MS06");
}
