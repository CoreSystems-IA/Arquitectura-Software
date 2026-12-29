using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.ListarAsignaciones.V1;

public static class ListarAsignacionesEndpoint
{
    public const int MaximoLeads = 100;

    public static RouteHandlerBuilder MapListarAsignaciones(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/asignaciones",
            async (
                string? estado,
                string[]? lead,
                ClaimsPrincipal usuario,
                IQueryHandler<ListarAsignacionesConsulta, IReadOnlyList<AsignacionDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                EstadoAsignacion? filtro = null;
                if (estado is not null)
                {
                    var valores = Enum.GetValues<EstadoAsignacion>().Where(e => ValorCls.De(e) == estado).ToList();
                    if (valores.Count == 0)
                    {
                        return Result
                            .Falla<IReadOnlyList<AsignacionDto>>(
                                Error.Validacion("MS12.VALIDACION", "El estado no existe.")
                            )
                            .AHttp();
                    }

                    filtro = valores[0];
                }

                Guid[]? leads = null;
                if (lead is { Length: > 0 })
                {
                    leads = [.. lead.Select(l => Guid.TryParse(l, out var id) ? id : Guid.Empty)];
                    if (leads.Length > MaximoLeads || leads.Contains(Guid.Empty))
                    {
                        return Result
                            .Falla<IReadOnlyList<AsignacionDto>>(
                                Error.Validacion("MS12.VALIDACION", $"Hasta {MaximoLeads} leads válidos.")
                            )
                            .AHttp();
                    }
                }

                // El jefe ve todas; el asesor, las suyas. Sin sub válido no ve ninguna.
                Guid? asesor = null;
                if (!usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.JefeComercial))
                {
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var sub);
                    asesor = sub;
                }

                return (
                    await manejador.HandleAsync(new(filtro, asesor, leads), cancelacion).ConfigureAwait(false)
                ).AHttp();
            }
        );
}
