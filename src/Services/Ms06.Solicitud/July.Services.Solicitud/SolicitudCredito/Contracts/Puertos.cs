using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Contracts;

public interface ISolicitudRepositorio
{
    Task<SolicitudCredito?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion);

    Task<SolicitudCredito?> BuscarPorLeadAsync(Guid idLead, CancellationToken cancelacion);

    /// <summary>El asesor del lead según MS-12; <c>null</c> si no se sabe.</summary>
    /// <summary>Las de esos estados, la más nueva primero.</summary>
    Task<IReadOnlyList<SolicitudCredito>> PorEstadoAsync(
        IReadOnlyCollection<EstadoSolicitud> estados,
        int maximo,
        CancellationToken cancelacion
    );

    /// <summary>Las de los leads del asesor (<c>ASESOR_LEAD</c>), la más nueva primero.</summary>
    Task<IReadOnlyList<SolicitudCredito>> DeAsesorAsync(
        Guid idAsesor,
        EstadoSolicitud? estado,
        int maximo,
        CancellationToken cancelacion
    );

    Task<AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion);

    void Agregar(SolicitudCredito solicitud);

    void Agregar(AsesorLead asesor);

    /// <summary>
    /// Guarda los cambios y los eventos en una transacción. <c>false</c> si otra escritura se adelantó; en ese
    /// caso descarta lo pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

/// <summary>Lectura de MS-04.</summary>
public interface IProspectos
{
    /// <summary><see cref="IdentidadProspecto.Ninguna"/> si no existe.</summary>
    Task<IdentidadProspecto> IdentidadAsync(Guid idProspecto, CancellationToken cancelacion);
}

public sealed record LineaVigente(string Nombre, decimal MontoMinimo);

public sealed record Condiciones(string? Motivo);

/// <summary>Lectura de MS-08. <c>null</c> si la línea no está vigente.</summary>
public interface ICatalogoLineas
{
    Task<LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion);

    Task<Condiciones?> CondicionesAsync(string codigo, decimal monto, int? plazo, CancellationToken cancelacion);
}

public sealed record SimulacionLeida(Guid IdSolicitud, string Linea);

/// <summary>Lectura de MS-07. <c>null</c> si no existe.</summary>
public interface ISimulaciones
{
    Task<SimulacionLeida?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion);
}

/// <summary>Otro servicio no respondió: es un 503 y no se guarda nada.</summary>
public sealed class DependenciaNoDisponibleException(Error error) : Exception(error?.Mensaje)
{
    public Error Error { get; } = error!;
}
