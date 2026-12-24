using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ConfirmarCita.V1;

public static class ConfirmarCitaEndpoint
{
    public static RouteHandlerBuilder MapConfirmarCita(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/citas/{id:guid}/confirmacion",
            async (Guid id, ICommandHandler<ConfirmarCitaComando, CitaDto> manejador, CancellationToken cancelacion) =>
                (await manejador.HandleAsync(new(id), cancelacion).ConfigureAwait(false)).AHttp()
        );
}
