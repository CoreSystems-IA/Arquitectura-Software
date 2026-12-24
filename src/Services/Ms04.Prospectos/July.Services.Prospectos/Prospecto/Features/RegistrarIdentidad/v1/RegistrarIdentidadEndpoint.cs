using July.BuildingBlocks.Core.Cqrs;
using July.Services.Prospectos.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Prospectos.Features.RegistrarIdentidad.V1;

public static class RegistrarIdentidadEndpoint
{
    public static RouteHandlerBuilder MapRegistrarIdentidad(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPatch(
                "/v1/prospectos/{id:guid}/identidad",
                async (
                    Guid id,
                    [FromBody] IdentidadPeticion peticion,
                    ICommandHandler<RegistrarIdentidadComando, ProspectoDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(
                                new(id, peticion.Nombres, peticion.Cedula, peticion.Correo, peticion.Telefono),
                                cancelacion
                            )
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<IdentidadPeticion>("MS04");
}
