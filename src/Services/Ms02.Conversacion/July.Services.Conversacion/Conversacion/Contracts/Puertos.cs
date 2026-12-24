using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Contracts;

public interface IConversacionRepositorio
{
    Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion);

    /// <summary>Con el historial en orden cronológico.</summary>
    Task<Conversacion?> ObtenerConHistorialAsync(Guid idConversacion, CancellationToken cancelacion);

    /// <summary>La que no está CERRADA; hay a lo más una por prospecto y canal.</summary>
    Task<Conversacion?> BuscarAbiertaAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion);

    Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion);

    Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion);

    void Agregar(Conversacion conversacion);

    /// <summary><c>false</c> si otra petición cambió la conversación; no queda nada pendiente.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

public sealed record ProspectoRespuesta(Guid IdProspecto, string? Telefono);

/// <summary>MS-04. Un fallo se propaga: quien llama decide si reintenta.</summary>
public interface IProspectos
{
    Task<ProspectoRespuesta> CrearAsync(
        Guid idProspecto,
        TipoCanal canal,
        string? telefono,
        CancellationToken cancelacion
    );

    Task<ProspectoRespuesta> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion);

    Task RegistrarConsentimientoAsync(
        Guid idProspecto,
        bool aceptado,
        string versionAviso,
        CancellationToken cancelacion
    );

    Task ConsultarSocioAsync(Guid idProspecto, CancellationToken cancelacion);
}

/// <summary>MS-05.</summary>
public interface ILeads
{
    /// <summary>Devuelve el número de seguimiento. Idempotente por conversación.</summary>
    Task<string> RegistrarAsync(
        Guid idProspecto,
        Guid idConversacion,
        string linea,
        string necesidad,
        CancellationToken cancelacion
    );
}

public sealed record IntencionRespuesta(Intencion Intencion, string? LineaCodigo);

/// <summary>MS-03.</summary>
public interface IComprension
{
    Task<IntencionRespuesta> DetectarAsync(Guid idConversacion, string texto, CancellationToken cancelacion);
}

public sealed record LineaOferta(string Codigo, string Nombre);

/// <summary>MS-08.</summary>
public interface ICatalogoLineas
{
    Task<IReadOnlyList<LineaOferta>> VigentesAsync(CancellationToken cancelacion);
}
