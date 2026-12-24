using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.RegistrarDatos.V1;

public static class RegistrarDatosEndpoint
{
    public static RouteHandlerBuilder MapRegistrarDatos(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/solicitudes/{id:guid}/datos",
                async (
                    Guid id,
                    [FromBody] RegistrarDatosPeticion peticion,
                    ICommandHandler<RegistrarDatosComando, RegistroDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(new(id, peticion.Datos!), cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<RegistrarDatosPeticion>("MS06");
}
