using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ConsultarAgenda.V1;

public static class ConsultarAgendaEndpoints
{
    public static RouteHandlerBuilder MapListarAgencias(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/agencias",
            async (
                IQueryHandler<ListarAgenciasConsulta, IReadOnlyList<AgenciaDto>> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(), cancelacion).ConfigureAwait(false)).AHttp()
        );

    public static RouteHandlerBuilder MapConsultarAgenda(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/agencias/{codigo}/horarios",
            async (
                string codigo,
                string? desde,
                string? hasta,
                IQueryHandler<ConsultarAgendaConsulta, HorariosDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                var conDesde = FechaConZona.Leer(desde, out var inicio);
                var conHasta = FechaConZona.Leer(hasta, out var fin);
                if (!conDesde || (hasta is not null && (!conHasta || fin < inicio)))
                {
                    return ResultadosHttp.Problema(
                        Error.Validacion("MS10.VALIDACION", "La petición no es válida."),
                        new Dictionary<string, string[]>
                        {
                            [conDesde ? "hasta" : "desde"] = ["Fecha y hora con zona; hasta no es anterior a desde."],
                        }
                    );
                }

                return (
                    await manejador
                        .HandleAsync(new(codigo, inicio, conHasta ? fin : null), cancelacion)
                        .ConfigureAwait(false)
                ).AHttp();
            }
        );
}
