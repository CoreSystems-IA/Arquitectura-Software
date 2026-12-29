using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.ResolverSolicitud.V1;

public static class ResolverSolicitudEndpoints
{
    public static RouteHandlerBuilder MapEnviarAResolucion(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/solicitudes/{id:guid}/resolucion/envio",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                ICommandHandler<EnviarAResolucionComando, ResolucionDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                return (await manejador.HandleAsync(new(id, asesor), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );

    public static RouteHandlerBuilder MapResolverSolicitud(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/solicitudes/{id:guid}/resolucion",
                async (
                    Guid id,
                    ResolverSolicitudPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<ResolverSolicitudComando, ResolucionDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var colaborador);
                    var estado = ValorCls.A<EstadoSolicitud>(peticion.Estado!);
                    return (
                        await manejador.HandleAsync(new(id, estado, colaborador), cancelacion).ConfigureAwait(false)
                    ).AHttp();
                }
            )
            .Validar<ResolverSolicitudPeticion>("MS06");
}
