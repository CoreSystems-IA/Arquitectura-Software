using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.ProponerCambio.V1;

public static class ProponerCambioEndpoint
{
    public static RouteHandlerBuilder MapProponerCambio(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/parametros",
                async (
                    ProponerCambioPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<ProponerCambioComando, ParametroDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(new(peticion, usuario.IdColaborador()), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<ProponerCambioPeticion>("MS02");
}
