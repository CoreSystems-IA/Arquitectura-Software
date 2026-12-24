using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Models;
using July.Services.Simulaciones.ValueObjects;

namespace July.Services.Simulaciones.Contracts;

public interface ISimulacionRepositorio
{
    Task<Simulacion?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion);

    /// <summary>Todas las de la solicitud, por fecha de cálculo.</summary>
    Task<IReadOnlyList<Simulacion>> DeSolicitudAsync(Guid idSolicitud, CancellationToken cancelacion);

    void Agregar(Simulacion simulacion);

    /// <summary>
    /// Guarda los cambios y los eventos en una transacción. <c>false</c> si el identificador ya se guardó; en ese
    /// caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

/// <summary><c>Motivo</c> es nulo si las condiciones valen.</summary>
public sealed record Condiciones(string? Motivo, LineaVigente Linea);

/// <summary>Lectura de MS-08. <c>null</c> si la línea no está vigente.</summary>
public interface ICatalogoLineas
{
    Task<LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion);

    Task<Condiciones?> CondicionesAsync(string codigo, decimal monto, int plazo, CancellationToken cancelacion);
}

/// <summary>Otro servicio no respondió: es un 503 y no se guarda nada.</summary>
public sealed class DependenciaNoDisponibleException(Error error) : Exception(error?.Mensaje)
{
    public Error Error { get; } = error!;
}
