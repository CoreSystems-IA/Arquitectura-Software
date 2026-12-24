using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Catalogo.Features.ConsultarCatalogo.V1;

public static class ConsultarCatalogoEndpoints
{
    private const string Ruta = "/v1/lineas-credito";

    public static RouteGroupBuilder MapConsultarCatalogo(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        grupo.MapGet(
            Ruta,
            async (
                IQueryHandler<ObtenerLineasVigentesConsulta, IReadOnlyList<LineaDto>> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(), cancelacion).ConfigureAwait(false)).AHttp()
        );
        grupo.MapGet(
            Ruta + "/{codigo}",
            async (
                string codigo,
                IQueryHandler<ObtenerLineaConsulta, LineaDto> manejador,
                CancellationToken cancelacion
            ) => (await manejador.HandleAsync(new(codigo), cancelacion).ConfigureAwait(false)).AHttp()
        );
        grupo
            .MapGet(
                Ruta + "/{codigo}/condiciones",
                async (
                    string codigo,
                    decimal? monto,
                    int? plazo,
                    IQueryHandler<ValidarCondicionesConsulta, CondicionesDto> manejador,
                    CancellationToken cancelacion
                ) =>
                {
                    if (monto is not { } valor)
                    {
                        return NoValida("monto", "Es obligatorio.");
                    }

                    var resultado = await manejador
                        .HandleAsync(new(codigo, valor, plazo), cancelacion)
                        .ConfigureAwait(false);
                    return resultado.AHttp();
                }
            )
            // Un monto o plazo que no es número también sale como Problema.
            .WithMetadata(new PrefijoError("MS08"));
        grupo.MapGet(
            Ruta + "/{codigo}/requisitos",
            async (
                string codigo,
                string? condicion,
                IQueryHandler<ConsultarRequisitosConsulta, IReadOnlyList<string>> manejador,
                CancellationToken cancelacion
            ) =>
                Enum.GetValues<CondicionSocio>().Where(c => ValorCls.De(c) == condicion).ToList() is [var valor]
                    ? (await manejador.HandleAsync(new(codigo, valor), cancelacion).ConfigureAwait(false)).AHttp()
                    : NoValida("condicion", "Es SOCIO, NO_SOCIO o POR_VERIFICAR.")
        );
        return grupo;
    }

    private static IResult NoValida(string campo, string mensaje) =>
        ResultadosHttp.Problema(
            Error.Validacion("MS08.VALIDACION", "La petición no es válida."),
            new Dictionary<string, string[]> { [campo] = [mensaje] }
        );
}
