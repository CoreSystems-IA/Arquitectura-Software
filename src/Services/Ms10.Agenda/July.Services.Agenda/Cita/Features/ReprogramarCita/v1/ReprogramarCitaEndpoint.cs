using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ReprogramarCita.V1;

public static class ReprogramarCitaEndpoint
{
    public static RouteHandlerBuilder MapReprogramarCita(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/citas/{id:guid}/reprogramacion",
                async (
                    Guid id,
                    ReprogramarCitaPeticion peticion,
                    ICommandHandler<ReprogramarCitaComando, CitaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    _ = FechaConZona.Leer(peticion.FechaHora, out var fecha); // Ya la validó el validador.
                    return (await manejador.HandleAsync(new(id, fecha), cancelacion).ConfigureAwait(false)).AHttp();
                }
            )
            .Validar<ReprogramarCitaPeticion>("MS10");
}
