using July.Services.Prospectos.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Prospectos.Contracts;

public interface IProspectoRepositorio
{
    Task<Prospecto?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion);

    Task<Prospecto?> BuscarPorTelefonoWhatsappAsync(string telefono, CancellationToken cancelacion);

    /// <summary>Agrega y guarda. <c>false</c> si otra petición ya creó ese identificador.</summary>
    Task<bool> CrearAsync(Prospecto prospecto, CancellationToken cancelacion);

    /// <summary>Guarda los cambios y los eventos publicados, en la misma transacción.</summary>
    Task GuardarAsync(CancellationToken cancelacion);
}

/// <summary>CLS-01 <c>SistemaCore</c>.</summary>
public interface ISistemaCore
{
    Task<bool> ValidarCedulaAsync(string cedula, CancellationToken cancelacion);

    /// <summary>Completa el prospecto con lo que sabe el core y devuelve su condición.</summary>
    Task<CondicionSocio> ConsultarSocioAsync(Prospecto prospecto, CancellationToken cancelacion);
}

/// <summary>Sección <c>SistemaCore</c>.</summary>
public sealed class OpcionesSistemaCore
{
    public const string Seccion = "SistemaCore";

    public TimeSpan TiempoMaximoRespuesta { get; set; } = TimeSpan.FromSeconds(3);
}
