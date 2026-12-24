using System.Text;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Configuration;

namespace July.Services.Conversaciones.TestShared;

/// <summary>Datos ficticios.</summary>
public static class Datos
{
    public const string Telefono = "0991112233";
    public const string Bienvenida = "Hola, soy July.";
    public const string Aviso = "Aviso de privacidad de prueba.";
    public const string VersionAviso = "v1";
    public const string Menu = "¿En qué te ayudo?";
    public const string MenuBasico = "Información general.";

    public static readonly string Huella = new('a', 64);

    public static readonly LineaOferta Micro = new("MICRO", "Microcrédito");
    public static readonly LineaOferta Consumo = new("CONSUMO", "Consumo");

    public static IConfiguration ConfiguracionCifrado { get; } =
        new ConfigurationBuilder().AddInMemoryCollection(Cifrado()).Build();

    public static CifradorColumna Cifrador { get; } = new(new ProveedorLlavesConfiguracion(ConfiguracionCifrado));

    public static Dictionary<string, string?> Cifrado() =>
        new()
        {
            ["Cifrado:Llaves:1"] = Convert.ToBase64String(Encoding.UTF8.GetBytes("llave-de-prueba-de-32-bytes-0001")),
            ["Cifrado:LlaveIndice"] = Convert.ToBase64String(
                Encoding.UTF8.GetBytes("llave-de-prueba-de-32-bytes-0002")
            ),
        };

    public static string TelefonoCifrado(string telefono = Telefono) =>
        Convert.ToBase64String(Cifrador.Cifrar(telefono));

    public static MensajeRecibido Recibido(
        string contenido,
        TipoCanal canal = TipoCanal.Whatsapp,
        TipoMensaje tipo = TipoMensaje.Texto,
        string? opcion = null,
        string? idExterno = null,
        string? etiqueta = null,
        string? codigo = null,
        string? huella = null
    ) =>
        new(
            Guid.CreateVersion7(),
            idExterno ?? Guid.NewGuid().ToString("N"),
            canal,
            canal == TipoCanal.Whatsapp ? TelefonoCifrado() : null,
            canal == TipoCanal.Web ? huella ?? Huella : null,
            tipo,
            contenido,
            opcion is null ? [] : [opcion],
            tipo is TipoMensaje.Audio or TipoMensaje.Imagen ? ["media-1"] : [],
            DateTimeOffset.UtcNow,
            etiqueta,
            codigo
        );

    public static PlantillaMensaje Plantilla(
        TipoPlantilla tipo,
        string texto,
        string version = VersionAviso,
        string? clave = null,
        params string[] opciones
    ) =>
        PlantillaMensaje.Publicar(
            tipo,
            clave,
            version,
            texto,
            opciones,
            PlantillaMensaje.ExigeProveedor(tipo) ? "proveedor" : null,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow
        );

    public static List<PlantillaMensaje> Obligatorias() =>
        [
            Plantilla(TipoPlantilla.Bienvenida, Bienvenida),
            Plantilla(TipoPlantilla.AvisoPrivacidad, Aviso),
            Plantilla(TipoPlantilla.Menu, Menu, opciones: ["Solicitar un crédito", "Hablar con un asesor"]),
            Plantilla(TipoPlantilla.MenuBasico, MenuBasico, opciones: ["Horarios de atención"]),
        ];
}

public sealed class PublicadorEnMemoria : IEventPublisher
{
    public List<IntegrationEvent> Eventos { get; } = [];

    public IEnumerable<EnviarMensaje> Enviados => Eventos.OfType<EnviarMensaje>();

    public IEnumerable<EnviarAviso> Avisos => Eventos.OfType<EnviarAviso>();

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        Eventos.Add(evento);
        return Task.CompletedTask;
    }
}

public sealed class ConversacionesEnMemoria : IConversacionRepositorio
{
    public List<Conversacion> Conversaciones { get; } = [];

    /// <summary>El próximo guardado pierde la carrera contra otra petición.</summary>
    public bool Choca { get; set; }

    /// <summary>Con <see cref="Choca"/>: quien ganó fue una repetición del mismo mensaje.</summary>
    public bool GanaElRepetido { get; set; }

    public int Guardados { get; private set; }

    public Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion) =>
        Task.FromResult(Conversaciones.Find(c => c.IdConversacion == idConversacion));

    public Task<Conversacion?> ObtenerConHistorialAsync(Guid idConversacion, CancellationToken cancelacion) =>
        ObtenerAsync(idConversacion, cancelacion);

    public Task<Conversacion?> BuscarAbiertaAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion) =>
        Task.FromResult(
            Conversaciones.Find(c =>
                c.IdProspecto == idProspecto && c.Canal == canal && c.Estado != EstadoConversacion.Cerrada
            )
        );

    public Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion) =>
        Task.FromResult(Conversaciones.SelectMany(c => c.Historial).Any(m => m.IdExterno == idExterno));

    public Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion) =>
        Task.FromResult(
            Choca && !GanaElRepetido
                ? null
                : Conversaciones.SelectMany(c => c.Historial).FirstOrDefault(m => m.IdMensaje == idMensaje)
        );

    public void Agregar(Conversacion conversacion) => Conversaciones.Add(conversacion);

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        if (Choca)
        {
            return Task.FromResult(false);
        }

        Guardados++;
        return Task.FromResult(true);
    }
}

public sealed class PlantillasEnMemoria : IPlantillaRepositorio
{
    public List<PlantillaMensaje> Plantillas { get; } = Datos.Obligatorias();

    public bool VersionRepetida { get; set; }

    public Task<PlantillaMensaje?> VigenteAsync(TipoPlantilla tipo, CancellationToken cancelacion) =>
        Task.FromResult(Plantillas.LastOrDefault(p => p.Tipo == tipo && p.Clave is null));

    public Task<IReadOnlyList<PlantillaMensaje>> VigentesAsync(CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<PlantillaMensaje>>(Plantillas);

    public Task<bool> PublicarAsync(PlantillaMensaje plantilla, CancellationToken cancelacion)
    {
        if (VersionRepetida)
        {
            return Task.FromResult(false);
        }

        Plantillas.Add(plantilla);
        return Task.FromResult(true);
    }
}

/// <summary>La vigente de una clave es la última publicada.</summary>
public sealed class ParametrosEnMemoria : IParametroRepositorio
{
    private readonly List<Guid> _publicados = [];

    public List<Parametro> Parametros { get; } = [];

    /// <summary>El próximo guardado pierde: la fila queda como la devuelva esto (<c>null</c>, borrada).</summary>
    public Func<Parametro, Parametro?>? GanaOtro { get; set; }

    public int Lecturas { get; private set; }

    public Task<Parametro?> ObtenerAsync(Guid idParametro, CancellationToken cancelacion) =>
        Task.FromResult(Parametros.Find(p => p.IdParametro == idParametro));

    public Task<Parametro?> BuscarVigenteAsync(string clave, CancellationToken cancelacion) =>
        Task.FromResult(Vigentes().SingleOrDefault(p => p.Clave == clave));

    public Task<IReadOnlyList<Parametro>> VigentesAsync(CancellationToken cancelacion)
    {
        Lecturas++;
        return Task.FromResult<IReadOnlyList<Parametro>>([.. Vigentes()]);
    }

    public Task<IReadOnlyList<Parametro>> PendientesAsync(string clave, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Parametro>>([
            .. Parametros.Where(p => p.Clave == clave && p.AprobadoPor is null),
        ]);

    public Task<IReadOnlyList<string>> VersionesAsync(string clave, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<string>>([.. Parametros.Where(p => p.Clave == clave).Select(p => p.Version)]);

    public Task<bool> ProponerAsync(Parametro parametro, CancellationToken cancelacion)
    {
        if (Perder(parametro))
        {
            return Task.FromResult(false);
        }

        Parametros.Add(parametro);
        return Task.FromResult(true);
    }

    public Task<bool> PublicarAsync(Parametro parametro, CancellationToken cancelacion)
    {
        if (Perder(parametro))
        {
            return Task.FromResult(false);
        }

        _publicados.Add(parametro.IdParametro);
        return Task.FromResult(true);
    }

    public Task<bool> DescartarAsync(Parametro parametro, CancellationToken cancelacion)
    {
        if (Perder(parametro))
        {
            return Task.FromResult(false);
        }

        Parametros.Remove(parametro);
        return Task.FromResult(true);
    }

    private IEnumerable<Parametro> Vigentes() =>
        _publicados
            .Select(id => Parametros.Single(p => p.IdParametro == id))
            .GroupBy(p => p.Clave)
            .Select(g => g.Last());

    private bool Perder(Parametro parametro)
    {
        if (GanaOtro is not { } ganador)
        {
            return false;
        }

        GanaOtro = null;
        Parametros.RemoveAll(p => p.IdParametro == parametro.IdParametro);
        if (ganador(parametro) is { } fila)
        {
            Parametros.Add(fila);
        }

        return true;
    }
}

/// <summary>Como MS-04: el mismo teléfono es el mismo prospecto.</summary>
public sealed class ProspectosDoble : IProspectos
{
    private readonly Dictionary<string, Guid> _porTelefono = [];

    public List<(Guid Id, TipoCanal Canal, string? Telefono)> Creados { get; } = [];

    public List<(Guid Id, bool Aceptado, string Version)> Consentimientos { get; } = [];

    public List<Guid> ConsultasSocio { get; } = [];

    public Exception? Falla { get; set; }

    public Exception? FallaSocio { get; set; }

    public string? Telefono { get; set; } = Datos.Telefono;

    public Task<ProspectoRespuesta> CrearAsync(
        Guid idProspecto,
        TipoCanal canal,
        string? telefono,
        CancellationToken cancelacion
    )
    {
        Lanzar(Falla);
        var id = telefono is not null && _porTelefono.TryGetValue(telefono, out var previo) ? previo : idProspecto;
        if (telefono is not null)
        {
            _porTelefono[telefono] = id;
        }

        Creados.Add((id, canal, telefono));
        return Task.FromResult(new ProspectoRespuesta(id, telefono));
    }

    public Task<ProspectoRespuesta> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        Lanzar(Falla);
        return Task.FromResult(new ProspectoRespuesta(idProspecto, Telefono));
    }

    public Task RegistrarConsentimientoAsync(
        Guid idProspecto,
        bool aceptado,
        string versionAviso,
        CancellationToken cancelacion
    )
    {
        Lanzar(Falla);
        Consentimientos.Add((idProspecto, aceptado, versionAviso));
        return Task.CompletedTask;
    }

    public Task ConsultarSocioAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        ConsultasSocio.Add(idProspecto);
        Lanzar(FallaSocio);
        return Task.CompletedTask;
    }

    private static void Lanzar(Exception? falla)
    {
        if (falla is not null)
        {
            throw falla;
        }
    }
}

public sealed class LeadsDoble : ILeads
{
    public const string Numero = "PJL-ABCD2345";

    public List<(Guid Prospecto, Guid Conversacion, string Linea, string Necesidad)> Registrados { get; } = [];

    public Exception? Falla { get; set; }

    public Task<string> RegistrarAsync(
        Guid idProspecto,
        Guid idConversacion,
        string linea,
        string necesidad,
        CancellationToken cancelacion
    )
    {
        if (Falla is not null)
        {
            throw Falla;
        }

        Registrados.Add((idProspecto, idConversacion, linea, necesidad));
        return Task.FromResult(Numero);
    }
}

public sealed class ComprensionDoble : IComprension
{
    public List<string> Textos { get; } = [];

    public IntencionRespuesta Respuesta { get; set; } = new(Intencion.Desconocida, null);

    public Exception? Falla { get; set; }

    public Task<IntencionRespuesta> DetectarAsync(Guid idConversacion, string texto, CancellationToken cancelacion)
    {
        Textos.Add(texto);
        return Falla is null ? Task.FromResult(Respuesta) : Task.FromException<IntencionRespuesta>(Falla);
    }
}

public sealed class CatalogoDoble : ICatalogoLineas
{
    public List<LineaOferta> Lineas { get; } = [Datos.Micro, Datos.Consumo];

    public Exception? Falla { get; set; }

    public Task<IReadOnlyList<LineaOferta>> VigentesAsync(CancellationToken cancelacion) =>
        Falla is null
            ? Task.FromResult<IReadOnlyList<LineaOferta>>(Lineas)
            : Task.FromException<IReadOnlyList<LineaOferta>>(Falla);
}
