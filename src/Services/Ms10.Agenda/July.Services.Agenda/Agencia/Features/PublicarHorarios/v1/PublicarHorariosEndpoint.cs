using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.PublicarHorarios.V1;

public static class PublicarHorariosEndpoint
{
    public static RouteHandlerBuilder MapPublicarHorarios(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/agencias/{codigo}/horarios",
                async (
                    string codigo,
                    PublicarHorariosPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<PublicarHorariosComando, HorariosDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    // El sub del JWT interno: nunca llega en el cuerpo.
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var colaborador);
                    List<DateTimeOffset> horarios =
                    [
                        .. peticion.Horarios!.Select(t =>
                            FechaConZona.Leer(t, out var f) ? f : throw new InvalidOperationException()
                        ),
                    ];
                    return (
                        await manejador
                            .HandleAsync(
                                new(codigo, horarios, colaborador, usuario.FindFirst(ClaimsJuly.Agencia)?.Value),
                                cancelacion
                            )
                            .ConfigureAwait(false)
                    ).AHttp();
                }
            )
            .Validar<PublicarHorariosPeticion>("MS10");
}
