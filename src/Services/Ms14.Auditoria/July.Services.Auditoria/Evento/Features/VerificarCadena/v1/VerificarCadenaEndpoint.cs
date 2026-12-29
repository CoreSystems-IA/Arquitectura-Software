using July.BuildingBlocks.Core.Cqrs;
using July.Services.Auditoria.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Auditoria.Features.VerificarCadena.V1;

public static class VerificarCadenaEndpoint
{
    public static RouteHandlerBuilder MapVerificarCadena(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/bitacora/verificacion",
            async (IQueryHandler<VerificarCadenaConsulta, VerificacionDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
