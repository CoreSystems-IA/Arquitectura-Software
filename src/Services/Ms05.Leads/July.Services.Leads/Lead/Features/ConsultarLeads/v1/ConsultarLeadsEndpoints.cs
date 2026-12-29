using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Leads.Dtos.V1;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Leads.Features.ConsultarLeads.V1;

public static class ConsultarLeadsEndpoints
{
    public static RouteHandlerBuilder MapObtenerLead(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/leads/{id:guid}",
            async (
                Guid id,
                ClaimsPrincipal usuario,
                IQueryHandler<ObtenerLeadConsulta, LeadDetalleDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id, SoloAsesor(usuario)), cancelacion).ConfigureAwait(false)).AHttp()
        );

    public static RouteHandlerBuilder MapListarLeads(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/leads",
            async (
                string? estado,
                Guid? asesor,
                Guid? despuesDe,
                ClaimsPrincipal usuario,
                IQueryHandler<ListarLeadsConsulta, IReadOnlyList<LeadDetalleDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                EstadoLead? filtro = null;
                if (estado is not null)
                {
                    var valores = Enum.GetValues<EstadoLead>().Where(e => ValorCls.De(e) == estado).ToList();
                    if (valores.Count == 0)
                    {
                        return Result
                            .Falla<IReadOnlyList<LeadDetalleDto>>(
                                Error.Validacion("MS05.VALIDACION", "El estado no existe.")
                            )
                            .AHttp();
                    }

                    filtro = valores[0];
                }

                // Un asesor solo lista los suyos: el filtro que pida no cuenta.
                return (
                    await manejador
                        .HandleAsync(new(filtro, SoloAsesor(usuario) ?? asesor, despuesDe), cancelacion)
                        .ConfigureAwait(false)
                ).AHttp();
            }
        );

    /// <summary>
    /// <c>null</c> si no hay que limitar: un servicio o el jefe comercial. Un asesor sin <c>sub</c> válido no ve nada.
    /// </summary>
    private static Guid? SoloAsesor(ClaimsPrincipal usuario)
    {
        if (
            !usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.Asesor)
            || usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.JefeComercial)
        )
        {
            return null;
        }

        return Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
    }
}
