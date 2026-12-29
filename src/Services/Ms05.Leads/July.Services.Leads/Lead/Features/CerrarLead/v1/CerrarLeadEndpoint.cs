using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Leads.Dtos.V1;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Leads.Features.CerrarLead.V1;

public static class CerrarLeadEndpoint
{
    public static RouteHandlerBuilder MapCerrarLead(this IEndpointRouteBuilder rutas) =>
        rutas
            .MapPost(
                "/v1/leads/{id:guid}/cierre",
                async (
                    Guid id,
                    CerrarLeadPeticion peticion,
                    ClaimsPrincipal usuario,
                    ICommandHandler<CerrarLeadComando, LeadDetalleDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    // El asesor es el «sub» del JWT: nunca llega en el cuerpo.
                    _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                    var estado = ValorCls.A<EstadoLead>(peticion.Estado!);
                    return (
                        await manejador
                            .HandleAsync(new(id, asesor, estado, peticion.Motivo), cancelacion)
                            .ConfigureAwait(false)
                    ).AHttp();
                }
            )
            .Validar<CerrarLeadPeticion>("MS05");
}
