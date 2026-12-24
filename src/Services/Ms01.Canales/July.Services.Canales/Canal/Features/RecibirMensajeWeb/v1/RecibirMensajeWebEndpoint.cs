using July.BuildingBlocks.Core.Cqrs;
using July.Services.Canales.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Canales.Features.RecibirMensajeWeb.V1;

public static class RecibirMensajeWebEndpoint
{
    public static RouteHandlerBuilder MapRecibirMensajeWeb(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/canales/web/mensajes",
                async (
                    CuerpoMensajeWeb cuerpo,
                    [FromHeader(Name = "X-Token-Sesion")] string? token,
                    ICommandHandler<RecibirMensajeWebComando, bool> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    var resultado = await manejador
                        .HandleAsync(new(token, cuerpo.IdExterno!, cuerpo.Contenido!), cancelacion)
                        .ConfigureAwait(false);
                    return resultado.Exito ? Results.Accepted() : ResultadosHttp.Problema(resultado.Error);
                }
            )
            .Validar<CuerpoMensajeWeb>("MS01");
}
