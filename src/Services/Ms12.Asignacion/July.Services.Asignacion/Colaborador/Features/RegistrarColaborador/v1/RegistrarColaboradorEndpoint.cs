using July.BuildingBlocks.Core.Cqrs;
using July.Services.Asignacion.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.RegistrarColaborador.V1;

public static class RegistrarColaboradorEndpoint
{
    public static RouteHandlerBuilder MapRegistrarColaborador(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/colaboradores/{id:guid}",
                async (
                    Guid id,
                    RegistrarColaboradorPeticion peticion,
                    ICommandHandler<RegistrarColaboradorComando, ColaboradorDto> manejador,
                    CancellationToken cancelacion
                ) => (await manejador.HandleAsync(new(id, peticion), cancelacion).ConfigureAwait(false)).AHttp()
            )
            .Validar<RegistrarColaboradorPeticion>("MS12");
}
