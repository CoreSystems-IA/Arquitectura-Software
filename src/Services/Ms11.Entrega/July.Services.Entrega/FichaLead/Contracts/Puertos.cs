using System.Text.Json.Serialization;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Entrega.Contracts;

public interface IFichaRepositorio
{
    Task<FichaLead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion);

    /// <summary>Las que ya toca armar, las que más esperan primero.</summary>
    Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion);

    Task<IReadOnlyList<FichaLead>> DelProspectoAsync(Guid idProspecto, CancellationToken cancelacion);

    void Agregar(FichaLead ficha);

    /// <summary>
    /// Guarda los cambios y los eventos publicados. <c>false</c> si otro escribió antes; en ese caso descarta lo
    /// pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

/// <summary>El servicio leído no respondió. El mensaje no lleva datos personales.</summary>
public sealed class DependenciaNoDisponibleException(Error error) : Exception(error.Mensaje)
{
    public Error Error { get; } = error;
}

public sealed record ProspectoLeido(
    string? Nombres,
    string? Cedula,
    string? Telefono,
    string? Correo,
    CondicionSocio CondicionSocio,
    int? Edad,
    string? ActividadRegistrada,
    // Sin esto, una respuesta sin el campo descartaría la ficha.
    [property: JsonRequired] bool ConsentimientoAceptado
);

public sealed record LeadLeido(
    string NumeroSeguimiento,
    string Necesidad,
    EstadoLead Estado,
    string? MotivoCierre = null
);

public sealed record SolicitudLeida(
    decimal? Monto,
    int? Plazo,
    string? Destino,
    decimal? IngresosMensuales,
    OrigenDato? IngresosOrigen,
    string? ActividadEconomica,
    OrigenDato? ActividadOrigen,
    Guid? IdSimulacionElegida
);

public sealed record SimulacionLeida(string VersionLinea, decimal Tasa, decimal CuotaMensual, decimal TotalPagar);

/// <summary>MS-04. <c>null</c> si no existe.</summary>
public interface IProspectos
{
    Task<ProspectoLeido?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion);
}

/// <summary>MS-05.</summary>
public interface ILeads
{
    Task<LeadLeido?> ObtenerAsync(Guid idLead, CancellationToken cancelacion);
}

/// <summary>MS-06.</summary>
public interface ISolicitudes
{
    Task<SolicitudLeida?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion);
}

/// <summary>MS-07.</summary>
public interface ISimulaciones
{
    Task<SimulacionLeida?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion);
}
