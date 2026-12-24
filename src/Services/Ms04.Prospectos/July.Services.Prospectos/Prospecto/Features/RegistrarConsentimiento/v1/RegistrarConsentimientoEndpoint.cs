using July.BuildingBlocks.Core.Cqrs;
using July.Services.Prospectos.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Prospectos.Features.RegistrarConsentimiento.V1;

public static class RegistrarConsentimientoEndpoint
{
    public static RouteHandlerBuilder MapRegistrarConsentimiento(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/prospectos/{id:guid}/consentimiento",
                async (
                    Guid id,
                    [FromBody] ConsentimientoPeticion peticion,
                    ICommandHandler<RegistrarConsentimientoComando, ProspectoDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(new(id, peticion.Aceptado!.Value, peticion.VersionAviso!), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<ConsentimientoPeticion>("MS04");
}
