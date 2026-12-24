using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Dtos.V1;

namespace July.Services.Simulaciones.Features.ConsultarSimulacion.V1;

public sealed record ObtenerSimulacionConsulta(Guid IdSimulacion) : IQuery<SimulacionDto>;

public sealed record GenerarTablaConsulta(Guid IdSimulacion) : IQuery<IReadOnlyList<CuotaDto>>;

public sealed record ListarSimulacionesConsulta(Guid IdSolicitud) : IQuery<IReadOnlyList<SimulacionDto>>;

public sealed class ObtenerSimulacionManejador(ISimulacionRepositorio simulaciones)
    : IQueryHandler<ObtenerSimulacionConsulta, SimulacionDto>
{
    public async Task<Result<SimulacionDto>> HandleAsync(
        ObtenerSimulacionConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var s = await simulaciones.ObtenerAsync(consulta.IdSimulacion, cancelacion).ConfigureAwait(false);
        return s is null ? Errores.NoEncontrada : SimulacionDto.De(s);
    }
}

/// <summary>CU-08 flujo 2, pasos 40 y 41.</summary>
public sealed class GenerarTablaManejador(ISimulacionRepositorio simulaciones)
    : IQueryHandler<GenerarTablaConsulta, IReadOnlyList<CuotaDto>>
{
    public async Task<Result<IReadOnlyList<CuotaDto>>> HandleAsync(
        GenerarTablaConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var s = await simulaciones.ObtenerAsync(consulta.IdSimulacion, cancelacion).ConfigureAwait(false);
        if (s is null)
        {
            return Errores.NoEncontrada;
        }

        return Result.Ok<IReadOnlyList<CuotaDto>>([
            .. s.GenerarTablaAmortizacion().Select(c => new CuotaDto(c.Numero, c.Valor, c.Capital, c.Interes, c.Saldo)),
        ]);
    }
}

/// <summary>CU-08 flujo 2, paso 48: comparar escenarios.</summary>
public sealed class ListarSimulacionesManejador(ISimulacionRepositorio simulaciones)
    : IQueryHandler<ListarSimulacionesConsulta, IReadOnlyList<SimulacionDto>>
{
    public async Task<Result<IReadOnlyList<SimulacionDto>>> HandleAsync(
        ListarSimulacionesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var todas = await simulaciones.DeSolicitudAsync(consulta.IdSolicitud, cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<SimulacionDto>>([.. todas.Select(SimulacionDto.De)]);
    }
}
