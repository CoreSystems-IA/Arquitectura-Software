using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Dtos.V1;
using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Entrega.Features.ConsultarEntregas.V1;

public static class ConsultarEntregasEndpoint
{
    public static RouteHandlerBuilder MapConsultarEntregas(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet(
            "/v1/entregas",
            async (
                string? estado,
                IQueryHandler<ListarEntregasConsulta, IReadOnlyList<EntregaDto>> manejador,
                CancellationToken cancelacion
            ) =>
            {
                EstadoSincronizacion? filtro = null;
                if (estado is not null)
                {
                    var valores = Enum.GetValues<EstadoSincronizacion>().Where(e => ValorCls.De(e) == estado).ToList();
                    if (valores.Count == 0)
                    {
                        return Result
                            .Falla<IReadOnlyList<EntregaDto>>(
                                Error.Validacion("MS11.VALIDACION", "El estado no existe.")
                            )
                            .AHttp();
                    }

                    filtro = valores[0];
                }

                return (await manejador.HandleAsync(new(filtro), cancelacion).ConfigureAwait(false)).AHttp();
            }
        );
}
