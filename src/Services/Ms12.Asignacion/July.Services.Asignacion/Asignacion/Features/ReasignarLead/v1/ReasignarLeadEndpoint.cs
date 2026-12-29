using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.ReasignarLead.V1;

public static class ReasignarLeadEndpoint
{
    public static RouteHandlerBuilder MapReasignarLead(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/asignaciones/{idLead:guid}/reasignacion",
            async (
                Guid idLead,
                ReasignarPeticion? peticion,
                ICommandHandler<ReasignarLeadComando, AsignacionDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                if (peticion is null)
                {
                    return Result.Falla<AsignacionDto>(Error.Validacion("MS12.VALIDACION", "Falta el cuerpo.")).AHttp();
                }

                var comando = new ReasignarLeadComando(idLead, peticion.IdAsesorActual);
                return (await manejador.HandleAsync(comando, cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
