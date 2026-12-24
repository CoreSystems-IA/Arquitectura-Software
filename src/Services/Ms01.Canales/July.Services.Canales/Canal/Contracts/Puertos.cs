using July.Services.Canales.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Canales.Contracts;

/// <summary>Mensaje ya unificado, a la espera de publicarse. El teléfono solo va cifrado.</summary>
public sealed record MensajeEnCola(
    Guid IdMensaje,
    string IdExterno,
    TipoCanal Canal,
    string? TelefonoCifrado,
    string? HuellaSesion,
    TipoMensaje Tipo,
    string Contenido,
    IReadOnlyList<string> Opciones,
    IReadOnlyList<string> Adjuntos,
    DateTimeOffset FechaHora,
    string? CampanaEtiqueta
);

/// <summary><c>Mensaje</c> es <c>null</c> si la entrada no se puede leer.</summary>
public sealed record EntradaCola(string Id, MensajeEnCola? Mensaje);

/// <summary>Cola de entrada. Una entrada sigue pendiente, y se vuelve a leer, hasta que se confirma.</summary>
public interface IColaEntrada
{
    /// <summary>Atómico: devuelve <c>false</c>, sin encolar, si <c>IdExterno</c> ya se había recibido.</summary>
    Task<bool> EncolarAsync(MensajeEnCola mensaje, CancellationToken cancelacion);

    /// <summary>Hasta <paramref name="maximo"/> entradas pendientes, de la más antigua a la más nueva.</summary>
    Task<IReadOnlyList<EntradaCola>> LeerAsync(int maximo, CancellationToken cancelacion);

    Task ConfirmarAsync(IReadOnlyList<string> ids, CancellationToken cancelacion);

    /// <summary>Entradas sin confirmar.</summary>
    Task<long> ContarPendientesAsync(CancellationToken cancelacion);
}

public sealed record SesionWeb(string PaginaOrigen);

/// <summary>Sesiones del widget por la huella SHA-256 del token; el token no se guarda.</summary>
public interface ISesionesWeb
{
    Task GuardarAsync(string huella, SesionWeb sesion, TimeSpan vigencia, CancellationToken cancelacion);

    /// <summary><c>null</c> si no existe o ya venció.</summary>
    Task<SesionWeb?> LeerAsync(string huella, CancellationToken cancelacion);
}

public sealed record MensajeSalida(
    Guid IdMensaje,
    TipoMensaje Tipo,
    string Contenido,
    IReadOnlyList<string> Opciones,
    IReadOnlyList<string> Adjuntos
);

/// <summary><c>Id</c> es la posición en la salida de la sesión: sirve para retomar.</summary>
public sealed record EntradaSalida(string Id, MensajeSalida Mensaje);

/// <summary>Salida del widget, por sesión. Guarda solo lo más reciente y por tiempo limitado.</summary>
public interface ISalidaWeb
{
    Task DejarAsync(string huellaSesion, MensajeSalida mensaje, CancellationToken cancelacion);

    /// <summary>Lo posterior a <paramref name="desde"/> (todo si es <c>null</c>), en orden.</summary>
    Task<IReadOnlyList<EntradaSalida>> LeerAsync(string huellaSesion, string? desde, CancellationToken cancelacion);
}

public interface IAvisosEspera
{
    /// <summary>Atómico: <c>true</c> solo la primera vez por remitente hasta que venza.</summary>
    Task<bool> MarcarAsync(string remitente, TimeSpan vigencia, CancellationToken cancelacion);
}

/// <summary>
/// El adaptador real debe usar el texto de cada opción como <c>id</c> del botón: MS-02 compara lo que
/// vuelve en <c>Opciones[0]</c> con el texto de sus opciones. Los límites de WhatsApp en largo y cantidad
/// de botones no están tratados.
/// </summary>
public interface ICanalWhatsapp
{
    Task EnviarAsync(string telefono, MensajeSalida mensaje, CancellationToken cancelacion);
}

public interface IVerificadorFirmaWhatsapp
{
    /// <summary>CU-08 flujo 1, paso 3, sobre los bytes tal como llegaron.</summary>
    bool VerificarAutenticidad(ReadOnlyMemory<byte> cuerpo, string? firma);
}

public interface ICampanas
{
    /// <summary>La campaña con ese código si está vigente en <paramref name="fecha"/>.</summary>
    Task<Campana?> BuscarVigenteAsync(string codigo, DateOnly fecha, CancellationToken cancelacion);
}

/// <summary>Lo publicado desde la cola: el outbox del servicio.</summary>
public interface IRegistroEntrantes
{
    Task<bool> YaRegistradoAsync(Guid idMensaje, CancellationToken cancelacion);

    Task GuardarAsync(CancellationToken cancelacion);
}
