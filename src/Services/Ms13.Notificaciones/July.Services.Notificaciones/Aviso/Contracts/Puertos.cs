using July.Services.Notificaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Notificaciones.Contracts;

/// <summary>Lo que se entrega al servicio externo, que resuelve el correo de cada persona.</summary>
public sealed record AvisoSaliente(
    Guid IdAviso,
    RolColaborador? RolDestino,
    Guid? IdColaborador,
    string? Agencia,
    string Contenido
)
{
    // El contenido no va a los registros.
    public override string ToString() => $"AvisoSaliente {IdAviso}";
}

public interface IServicioNotificaciones
{
    Task EnviarAsync(AvisoSaliente aviso, CancellationToken cancelacion);
}

/// <summary>El servicio de notificaciones no aceptó el aviso.</summary>
public sealed class ServicioNotificacionesNoDisponibleException()
    : Exception("El servicio de notificaciones no respondió.");

/// <summary>Sección <c>Notificaciones</c>.</summary>
public sealed class OpcionesNotificaciones
{
    public const string Seccion = "Notificaciones";

    public int MaxIntentos { get; set; } = 5;

    public TimeSpan EsperaInicial { get; set; } = TimeSpan.FromSeconds(30);
}

public sealed record AvisoLeido(Aviso Aviso, DateTimeOffset? LeidoEn);

public interface IAvisoRepositorio
{
    Task<Aviso?> ObtenerAsync(Guid idAviso, CancellationToken cancelacion);

    Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion);

    /// <summary>Los que ve el lector, el más nuevo primero.</summary>
    Task<IReadOnlyList<AvisoLeido>> ListarAsync(
        Lector lector,
        bool soloNoLeidos,
        DateTimeOffset? antesDe,
        int maximo,
        CancellationToken cancelacion
    );

    Task<DateTimeOffset?> LeidoEnAsync(Guid idAviso, Guid idColaborador, CancellationToken cancelacion);

    void Agregar(Aviso aviso);

    void Agregar(EnvioAviso envio);

    void Agregar(LecturaAviso lectura);

    /// <summary><c>false</c> si otro escribió antes o la clave ya existe; descarta lo pendiente.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
