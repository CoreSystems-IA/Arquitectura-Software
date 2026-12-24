using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Dtos.V1;
using Microsoft.AspNetCore.Builder;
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

    public static RouteHandlerBuilder MapListarCitas(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/citas",
            async (
                string? lead,
                IQueryHandler<ListarCitasConsulta, IReadOnlyList<CitaDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                if (!Guid.TryParse(lead, out var id))
                {
                    return ResultadosHttp.Problema(
                        Error.Validacion("MS10.VALIDACION", "La petición no es válida."),
                        new Dictionary<string, string[]> { ["lead"] = ["Es obligatorio."] }
                    );
                }

                return (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
