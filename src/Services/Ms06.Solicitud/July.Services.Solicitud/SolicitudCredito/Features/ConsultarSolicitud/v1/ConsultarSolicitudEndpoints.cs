using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.ConsultarSolicitud.V1;

public static class ConsultarSolicitudEndpoints
{
    private const string Ruta = "/v1/solicitudes/{id:guid}";

    /// <summary>Aparte de las otras dos lecturas: la admite también MS-09.</summary>
    public static RouteHandlerBuilder MapObtenerSolicitud(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            Ruta,
            async (
                Guid id,
                IQueryHandler<ObtenerSolicitudConsulta, SolicitudDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );

    public static RouteGroupBuilder MapAvanceSolicitud(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        grupo.MapGet(
            Ruta + "/campo-pendiente",
            async (
                Guid id,
                IQueryHandler<ConsultarCampoPendienteConsulta, CampoPendienteDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
        grupo.MapGet(
            Ruta + "/resumen",
            async (
                Guid id,
                IQueryHandler<ResumirSolicitudConsulta, ResumenDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
        return grupo;
    }
}
