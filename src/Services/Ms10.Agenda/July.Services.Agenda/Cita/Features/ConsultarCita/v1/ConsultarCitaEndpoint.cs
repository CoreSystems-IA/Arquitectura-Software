using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ConsultarCita.V1;

public static class ConsultarCitaEndpoint
{
    public static RouteHandlerBuilder MapConsultarCita(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/citas/{id:guid}",
            async (Guid id, IQueryHandler<ObtenerCitaConsulta, CitaDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );

    /// <summary>Por lead (MS-02 y su asesor) o por agencia y rango (el Personal de la agencia).</summary>
    public static RouteHandlerBuilder MapListarCitas(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/citas",
            async (
                string? lead,
                string? agencia,
                string? desde,
                string? hasta,
                ClaimsPrincipal usuario,
                IQueryHandler<ListarCitasConsulta, IReadOnlyList<CitaDto>> porLead,
                IQueryHandler<ListarCitasDeAgenciaConsulta, IReadOnlyList<CitaDto>> porAgencia,
                IQueryHandler<ListarCitasDeAsesorConsulta, IReadOnlyList<CitaDto>> porAsesor,
                CancellationToken cancelacion
            ) =>
            {
                var esAsesor = usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.Asesor);
                var esAgencia = usuario.HasClaim(ClaimsJuly.Rol, RolesPanel.Agencia);
                if (lead is null && agencia is not null)
                {
                    if (!esAgencia || usuario.FindFirst(ClaimsJuly.Agencia)?.Value != agencia)
                    {
                        return Result.Falla<IReadOnlyList<CitaDto>>(Errores.OtraAgencia).AHttp();
                    }

                    if (
                        !FechaConZona.Leer(desde, out var inicio)
                        || !FechaConZona.Leer(hasta, out var fin)
                        || fin < inicio
                    )
                    {
                        return NoValida("desde", "«desde» y «hasta» con zona, en orden.");
                    }

                    return (
                        await porAgencia.HandleAsync(new(agencia, inicio, fin), cancelacion).ConfigureAwait(false)
                    ).AHttp();
                }

                // Sin lead ni agencia y con rango: las de los leads del asesor que consulta.
                if (lead is null && agencia is null && esAsesor && (desde ?? hasta) is not null)
                {
                    if (
                        !FechaConZona.Leer(desde, out var inicio)
                        || !FechaConZona.Leer(hasta, out var fin)
                        || fin < inicio
                    )
                    {
                        return NoValida("desde", "«desde» y «hasta» con zona, en orden.");
                    }

                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var propio);
                    return (
                        await porAsesor.HandleAsync(new(propio, inicio, fin), cancelacion).ConfigureAwait(false)
                    ).AHttp();
                }

                if (!Guid.TryParse(lead, out var id))
                {
                    return NoValida("lead", "Es obligatorio.");
                }

                if (esAgencia && !esAsesor)
                {
                    return Result.Falla<IReadOnlyList<CitaDto>>(Errores.SinAcceso).AHttp();
                }

                Guid? solo = null;
                if (esAsesor)
                {
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var sub);
                    solo = sub;
                }

                return (await porLead.HandleAsync(new(id, solo), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );

    private static IResult NoValida(string campo, string motivo) =>
        ResultadosHttp.Problema(
            Error.Validacion("MS10.VALIDACION", "La petición no es válida."),
            new Dictionary<string, string[]> { [campo] = [motivo] }
        );
}
