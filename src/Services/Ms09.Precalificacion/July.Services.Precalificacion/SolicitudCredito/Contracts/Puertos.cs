using System.Text.Json.Serialization;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.Contracts;

// Solo se lee lo que la decisión usa: de la identidad no llega nada.
public sealed record SolicitudLeida(
    Guid IdLead,
    Guid IdProspecto,
    string Linea,
    [property: JsonRequired] EstadoSolicitud Estado,
    decimal? IngresosMensuales,
    Guid? IdSimulacionElegida,
    DateTimeOffset? SimulacionElegidaEn
);

public sealed record SimulacionLeida(Guid IdSolicitud, string Linea, [property: JsonRequired] decimal CuotaMensual);

// Sin JsonRequired, una respuesta sin condición se leería como SOCIO.
public sealed record ProspectoLeido(int? Edad, [property: JsonRequired] CondicionSocio CondicionSocio);

/// <summary>Lectura de MS-06. <c>null</c> si no existe.</summary>
public interface ISolicitudes
{
    Task<SolicitudLeida?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion);
}

/// <summary>Lectura de MS-07. <c>null</c> si no existe.</summary>
public interface ISimulaciones
{
    Task<SimulacionLeida?> ObtenerAsync(Guid idSimulacion, CancellationToken cancelacion);
}

/// <summary>Lectura de MS-04, que es quien habla con el sistema core. <c>null</c> si no existe.</summary>
public interface IProspectos
{
    Task<ProspectoLeido?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion);
}

/// <summary>Lo ya publicado: MS-09 no guarda precalificaciones, solo sus eventos.</summary>
public interface IEmisiones
{
    Task<bool> EmitidoAsync(Guid idEvento, CancellationToken cancelacion);

    /// <summary>
    /// Guarda los eventos en una transacción. <c>false</c> si otra petición se adelantó; en ese caso descarta lo
    /// pendiente.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

/// <summary>Otro servicio no respondió: es un 503 y no se publica nada.</summary>
public sealed class DependenciaNoDisponibleException(Error error) : Exception(error?.Mensaje)
{
    public Error Error { get; } = error!;
}
