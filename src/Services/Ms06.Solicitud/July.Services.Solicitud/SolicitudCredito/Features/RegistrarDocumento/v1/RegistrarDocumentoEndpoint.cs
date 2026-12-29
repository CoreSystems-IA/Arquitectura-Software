using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Solicitudes.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Features.RegistrarDocumento.V1;

public static class RegistrarDocumentoEndpoint
{
    public static RouteHandlerBuilder MapRegistrarDocumento(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/solicitudes/{id:guid}/documentos",
                async (
                    Guid id,
                    RegistrarDocumentoPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<RegistrarDocumentoComando, ResolucionDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    // El asesor es el «sub» del JWT: nunca llega en el cuerpo.
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                    return (
                        await manejador
                            .HandleAsync(new(id, peticion.Documento!, asesor), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp();
                }
            )
            .Validar<RegistrarDocumentoPeticion>("MS06");
}
