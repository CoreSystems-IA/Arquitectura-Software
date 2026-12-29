using System.Security.Claims;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Dtos.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.MarcarDisponibilidad.V1;

public static class MarcarDisponibilidadEndpoint
{
    public static RouteHandlerBuilder MapMarcarDisponibilidad(this IEndpointRouteBuilder rutas) =>
        rutas.MapPut(
            "/v1/asesores/yo/disponibilidad",
            async (
                DisponibilidadPeticion? peticion,
                ClaimsPrincipal usuario,
                ICommandHandler<MarcarDisponibilidadComando, ColaboradorDto> manejador,
                CancellationToken cancelacion
            ) =>
            {
                if (peticion?.Disponible is not { } disponible)
                {
                    return Result
                        .Falla<ColaboradorDto>(Error.Validacion("MS12.VALIDACION", "Falta disponible."))
                        .AHttp();
                }

                _ = Guid.TryParse(usuario.FindFirst("sub")?.Value, out var asesor);
                return (
                    await manejador.HandleAsync(new(asesor, disponible), cancelacion).ConfigureAwait(false)
                ).AHttp();
            }
        );
}
