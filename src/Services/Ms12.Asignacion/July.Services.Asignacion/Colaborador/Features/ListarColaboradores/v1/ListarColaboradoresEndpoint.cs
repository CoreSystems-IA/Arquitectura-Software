using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Asignacion.Features.ListarColaboradores.V1;

public static class ListarColaboradoresEndpoint
{
    public static RouteHandlerBuilder MapListarColaboradores(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/colaboradores",
            async (
                string? rol,
                IQueryHandler<ListarColaboradoresConsulta, IReadOnlyList<ColaboradorDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                RolColaborador? filtro = null;
                if (rol is not null)
                {
                    var valores = Enum.GetValues<RolColaborador>().Where(r => ValorCls.De(r) == rol).ToList();
                    if (valores.Count == 0)
                    {
                        return Result
                            .Falla<IReadOnlyList<ColaboradorDto>>(
                                Error.Validacion("MS12.VALIDACION", "El rol no existe.")
                            )
                            .AHttp();
                    }

                    filtro = valores[0];
                }

                return (await manejador.HandleAsync(new(filtro), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
