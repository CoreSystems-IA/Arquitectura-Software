using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.ReservarCita.V1;

public static class ReservarCitaEndpoint
{
    public static RouteHandlerBuilder MapReservarCita(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/citas",
                async (
                    ReservarCitaPeticion peticion,
                    ICommandHandler<ReservarCitaComando, CitaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    _ = FechaConZona.Leer(peticion.FechaHora, out var fecha); // Ya la validó el validador.
                    var comando = new ReservarCitaComando(
                        peticion.IdCita!.Value,
                        peticion.IdLead!.Value,
                        peticion.Agencia!,
                        fecha
                    );
                    return (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp();
                }
            )
            .Validar<ReservarCitaPeticion>("MS10");
}
