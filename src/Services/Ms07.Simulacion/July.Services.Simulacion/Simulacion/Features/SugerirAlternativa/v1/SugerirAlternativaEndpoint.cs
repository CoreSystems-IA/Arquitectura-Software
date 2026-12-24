using July.BuildingBlocks.Core.Cqrs;
using July.Services.Simulaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Simulaciones.Features.SugerirAlternativa.V1;

public static class SugerirAlternativaEndpoint
{
    public static RouteHandlerBuilder MapSugerirAlternativa(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/simulaciones/{id:guid}/alternativa",
                async (
                    Guid id,
                    [FromBody] SugerirAlternativaPeticion peticion,
                    ICommandHandler<SugerirAlternativaComando, AlternativaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(
                                new(id, peticion.IdSimulacion!.Value, peticion.CapacidadPago!.Value),
                                cancelacion
                            )
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<SugerirAlternativaPeticion>("MS07");
}
