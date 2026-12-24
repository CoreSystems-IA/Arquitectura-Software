using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Conversaciones.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;

public static class EnviarMensajeAsesorEndpoint
{
    public static RouteHandlerBuilder MapEnviarMensajeAsesor(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/conversaciones/{id:guid}/mensajes",
                async (
                    Guid id,
                    [FromBody] MensajeAsesorPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<EnviarMensajeAsesorComando, MensajeDto> manejador,
                    CancellationToken cancelacion
                ) =>
                    (
                        await manejador
                            .HandleAsync(
                                new(id, usuario.IdColaborador(), peticion.IdMensaje, peticion.Contenido!),
                                cancelacion
                            )
                            .ConfigureAwait(false)
                    ).AHttp()
            )
            .Validar<MensajeAsesorPeticion>("MS02");
}
