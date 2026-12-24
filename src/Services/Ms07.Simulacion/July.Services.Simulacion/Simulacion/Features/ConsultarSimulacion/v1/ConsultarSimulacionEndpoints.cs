using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Simulaciones.Features.ConsultarSimulacion.V1;

public static class ConsultarSimulacionEndpoints
{
    private const string Ruta = "/v1/simulaciones";

    /// <summary>Aparte de las otras dos lecturas: la admiten también MS-06 y MS-09.</summary>
    public static RouteHandlerBuilder MapObtenerSimulacion(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            Ruta + "/{id:guid}",
            async (
                Guid id,
                IQueryHandler<ObtenerSimulacionConsulta, SimulacionDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );

    public static RouteGroupBuilder MapCompararSimulaciones(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        grupo.MapGet(
            Ruta + "/{id:guid}/amortizacion",
            async (
                Guid id,
                IQueryHandler<GenerarTablaConsulta, IReadOnlyList<CuotaDto>> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
        grupo
            .MapGet(
                Ruta,
                async (
                    Guid? solicitud,
                    IQueryHandler<ListarSimulacionesConsulta, IReadOnlyList<SimulacionDto>> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    if (solicitud is not { } id)
                    {
                        return ResultadosHttp.Problema(
                            Error.Validacion("MS07.VALIDACION", "La petición no es válida."),
                            new Dictionary<string, string[]> { ["solicitud"] = ["Es obligatorio."] }
                        );
                    }

                    return (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp();
                }
            )
            // Un identificador que no es UUID también sale como Problema.
            .WithMetadata(new PrefijoError("MS07"));
        return grupo;
    }
}
