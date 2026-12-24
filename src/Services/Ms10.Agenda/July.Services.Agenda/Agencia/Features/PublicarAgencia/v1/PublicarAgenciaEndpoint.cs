using July.BuildingBlocks.Core.Cqrs;
using July.Services.Agenda.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Agenda.Features.PublicarAgencia.V1;

public static class PublicarAgenciaEndpoint
{
    public static RouteHandlerBuilder MapPublicarAgencia(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPut(
                "/v1/agencias/{codigo}",
                async (
                    string codigo,
                    PublicarAgenciaPeticion peticion,
                    ICommandHandler<PublicarAgenciaComando, AgenciaDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(new(codigo, peticion.Nombre!, peticion.Activa!.Value), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<PublicarAgenciaPeticion>("MS10");
}
