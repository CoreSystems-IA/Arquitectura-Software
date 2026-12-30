using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Catalogo.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Catalogo.Features.ConsultarCatalogo.V1;

public sealed record ObtenerLineasVigentesConsulta : IQuery<IReadOnlyList<LineaDto>>;

public sealed record ObtenerLineaConsulta(string Codigo) : IQuery<LineaDto>;

public sealed record ValidarCondicionesConsulta(string Codigo, decimal Monto, int? Plazo) : IQuery<CondicionesDto>;

public sealed record ConsultarRequisitosConsulta(string Codigo, CondicionSocio Condicion)
    : IQuery<IReadOnlyList<string>>;

public sealed class ObtenerLineasVigentesManejador(ILineaRepositorio lineas)
    : IQueryHandler<ObtenerLineasVigentesConsulta, IReadOnlyList<LineaDto>>
{
    public async Task<Result<IReadOnlyList<LineaDto>>> HandleAsync(
        ObtenerLineasVigentesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        var vigentes = await lineas.VigentesAsync(cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<LineaDto>>([.. vigentes.Select(LineaDto.De)]);
    }
}

public sealed class ObtenerLineaManejador(ILineaRepositorio lineas) : IQueryHandler<ObtenerLineaConsulta, LineaDto>
{
    public async Task<Result<LineaDto>> HandleAsync(ObtenerLineaConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var linea = await lineas.VigenteAsync(consulta.Codigo, cancelacion).ConfigureAwait(false);
        return linea is null ? Errores.NoVigente : LineaDto.De(linea);
    }
}

/// <summary>CU-08 flujo 2, pasos 40f y 41f.</summary>
public sealed class ValidarCondicionesManejador(ILineaRepositorio lineas)
    : IQueryHandler<ValidarCondicionesConsulta, CondicionesDto>
{
    public async Task<Result<CondicionesDto>> HandleAsync(
        ValidarCondicionesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var linea = await lineas.VigenteAsync(consulta.Codigo, cancelacion).ConfigureAwait(false);
        return linea is null
            ? Errores.NoVigente
            : new CondicionesDto(linea.ValidarCondiciones(consulta.Monto, consulta.Plazo), LineaDto.De(linea));
    }
}

/// <summary>CU-08 flujo 2, pasos 61, 62, 74, 75 y 75m.</summary>
public sealed class ConsultarRequisitosManejador(ILineaRepositorio lineas)
    : IQueryHandler<ConsultarRequisitosConsulta, IReadOnlyList<string>>
{
    public async Task<Result<IReadOnlyList<string>>> HandleAsync(
        ConsultarRequisitosConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var linea = await lineas.VigenteAsync(consulta.Codigo, cancelacion).ConfigureAwait(false);
        return linea is null
            ? Result.Falla<IReadOnlyList<string>>(Errores.NoVigente)
            : Result.Ok(linea.RequisitosPara(consulta.Condicion));
    }
}

internal static class Lecturas
{
    /// <summary>Sobre las vigentes, que son lo que se guarda en caché.</summary>
    public static async Task<LineaCredito?> VigenteAsync(
        this ILineaRepositorio lineas,
        string codigo,
        CancellationToken cancelacion
    )
    {
        var vigentes = await lineas.VigentesAsync(cancelacion).ConfigureAwait(false);
        return vigentes.SingleOrDefault(l => l.Codigo == codigo);
    }
}

internal static class Errores
{
    /// <summary>CU-08 flujo 2, A8.</summary>
    public static readonly Error NoVigente = Error.NoEncontrado(
        "MS08.LINEA_NO_VIGENTE",
        "La línea de crédito no está vigente."
    );
}
