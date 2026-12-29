using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ProgramarRecordatorio.V1;

public static class ProgramarRecordatorioEndpoint
{
    public static RouteHandlerBuilder MapProgramarRecordatorio(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/citas/{id:guid}/recordatorio",
                async (
                    Guid id,
                    ProgramarRecordatorioPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<ProgramarRecordatorioComando, CitaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    // El asesor es el «sub» del JWT: nunca llega en el cuerpo.
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                    _ = FechaConZona.Leer(peticion.Fecha, out var fecha);
                    return (
                        await manejador.HandleAsync(new(id, fecha, asesor), cancelacion).ConfigureAwait(false)
                    ).AHttp();
                }
            )
            .Validar<ProgramarRecordatorioPeticion>("MS10");
}
