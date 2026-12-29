using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Entrega.Dtos.V1;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Entrega.Features.ConsultarFicha.V1;

public static class ConsultarFichaEndpoint
{
    public static RouteHandlerBuilder MapConsultarFicha(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/fichas/{idLead:guid}",
            async (
                Guid idLead,
                ClaimsPrincipal usuario,
                IQueryHandler<ObtenerFichaConsulta, FichaDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                // El jefe comercial ve todas; un asesor, las suyas. Sin sub válido, ninguna.
                Guid? soloAsesor = null;
                if (!usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.JefeComercial))
                {
                    soloAsesor = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
                }

                return (
                    await manejador.HandleAsync(new(idLead, soloAsesor), cancelacion).ConfigureAwait(false)
                ).AHttp();
            }
        );
}
