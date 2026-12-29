using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.ConsultarRevision.V1;

public static class ConsultarRevisionEndpoints
{
    public static RouteHandlerBuilder MapListarRevisiones(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/solicitudes/revision",
            async (
                string? estado,
                string? lead,
                ClaimsPrincipal usuario,
                IQueryHandler<ListarRevisionesConsulta, IReadOnlyList<SolicitudRevisionDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                EstadoSolicitud? filtro = null;
                if (estado is not null)
                {
                    if (
                        Enum.GetValues<EstadoSolicitud>().Where(e => ValorCls.De(e) == estado).ToList()
                        is not [var valor]
                    )
                    {
                        return NoValida("El estado no existe.");
                    }

                    filtro = valor;
                }

                Guid? idLead = null;
                if (lead is not null)
                {
                    if (!Guid.TryParse(lead, out var valor))
                    {
                        return NoValida("El lead no es válido.");
                    }

                    idLead = valor;
                }

                return (
                    await manejador.HandleAsync(new(filtro, idLead, Lector(usuario)), cancelacion).ConfigureAwait(false)
                ).AHttp();
            }
        );

    public static RouteHandlerBuilder MapObtenerRevision(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/solicitudes/{id:guid}/revision",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                IQueryHandler<ObtenerRevisionConsulta, SolicitudRevisionDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id, Lector(usuario)), cancelacion).ConfigureAwait(false)).AHttp()
        );

    private static LectorSolicitud Lector(ClaimsPrincipal usuario) =>
        new(
            usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.ComiteCredito),
            usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.Asesor)
            && Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id)
                ? id
                : null
        );

    private static IResult NoValida(string motivo) =>
        ResultadosHttp.Problema(Error.Validacion("MS06.VALIDACION", motivo));
}
