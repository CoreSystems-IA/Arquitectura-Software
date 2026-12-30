using System.Globalization;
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

    /// <summary>Leer esta conversación falla.</summary>
    public Guid? Rota { get; set; }

    public Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion) =>
        idConversacion == Rota
            ? Task.FromException<Conversacion?>(new InvalidOperationException("rota"))
            : Task.FromResult(Conversaciones.Find(c => c.IdConversacion == idConversacion));

    public Task<IReadOnlyList<string>> OpcionesOfrecidasAsync(Guid idConversacion, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<string>>([
            .. Conversaciones
                .Find(c => c.IdConversacion == idConversacion)
                ?.Historial.LastOrDefault(m => m.Emisor == Emisor.July && m.Tipo == TipoMensaje.Texto)
                ?.Opciones.Select(o => o.Texto)
                ?? [],
        ]);

    public Task<IReadOnlyList<Guid>> VencidasAsync(
        DateTimeOffset limite,
        int omitir,
        int cuantas,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Guid>>([
            .. Conversaciones
                .Where(c => c.Vencida(limite))
                .OrderBy(c => c.FechaUltimaActividad)
                .Select(c => c.IdConversacion)
                .Skip(omitir)
                .Take(cuantas),
        ]);

    public Task<Conversacion?> ObtenerConHistorialAsync(Guid idConversacion, CancellationToken cancelacion) =>
        ObtenerAsync(idConversacion, cancelacion);

    public Task<Conversacion?> BuscarAbiertaAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion) =>
        Task.FromResult(
            Conversaciones.Find(c =>
                c.IdProspecto == idProspecto && c.Canal == canal && c.Estado != EstadoConversacion.Cerrada
            )
        );

    public Task<IReadOnlyList<Conversacion>> DeAsesorAsync(Guid idAsesor, int maximo, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<Conversacion>>([
            .. Conversaciones
                .Where(c =>
                    (c.IdAsesorAsignado == idAsesor && c.Estado != EstadoConversacion.Cerrada)
                    || (c.Estado == EstadoConversacion.Activa && c.UltimoPaso == Pasos.Derivada)
                )
                .OrderByDescending(c => c.FechaUltimaActividad)
                .Take(maximo),
        ]);

    public Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion) =>
        Task.FromResult(Conversaciones.SelectMany(c => c.Historial).Any(m => m.IdExterno == idExterno));

    public Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion) =>
        Task.FromResult(
            Choca && !GanaElRepetido
                ? null
                : Conversaciones.SelectMany(c => c.Historial).FirstOrDefault(m => m.IdMensaje == idMensaje)
        );

    public void Agregar(Conversacion conversacion) => Conversaciones.Add(conversacion);

    public List<RetiroPendiente> Retiros { get; } = [];

    public Task<Conversacion?> UltimaConAvisoAsync(Guid idProspecto, TipoCanal canal, CancellationToken cancelacion) =>
        Task.FromResult(
            Conversaciones
                .Where(c => c.IdProspecto == idProspecto && c.Canal == canal && c.VersionAviso is not null)
                .OrderByDescending(c => c.AbiertaEn)
                .FirstOrDefault()
        );

    public Task<RetiroPendiente?> BuscarRetiroAsync(string clave, CancellationToken cancelacion) =>
        Task.FromResult(Retiros.Find(r => r.Clave == clave));

    public Task<IReadOnlyList<RetiroPendiente>> RetirosAsync(int omitir, int cuantos, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<RetiroPendiente>>([
            .. Retiros.OrderBy(r => r.RecibidoEn).Skip(omitir).Take(cuantos),
        ]);

    public void Agregar(RetiroPendiente retiro) => Retiros.Add(retiro);

    public void Quitar(RetiroPendiente retiro) => Retiros.Remove(retiro);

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

    public bool Consentimiento { get; set; } = true;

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
        return Task.FromResult(
            new ProspectoRespuesta(
                idProspecto,
                Identidad.GetValueOrDefault(CampoSolicitud.Telefono, Telefono!),
                Identidad.GetValueOrDefault(CampoSolicitud.Nombres),
                Identidad.GetValueOrDefault(CampoSolicitud.Cedula),
                Identidad.GetValueOrDefault(CampoSolicitud.Correo),
                Condicion,
                Consentimiento
            )
        );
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

    /// <summary>Lo guardado en MS-04, sin enmascarar.</summary>
    public Dictionary<CampoSolicitud, string> Identidad { get; } = [];

    public CondicionSocio Condicion { get; set; } = CondicionSocio.NoSocio;

    /// <summary>El siguiente dato de identidad se rechaza así.</summary>
    public Rechazo? Rechazo { get; set; }

    public Task<Rechazo?> RegistrarIdentidadAsync(
        Guid idProspecto,
        CampoSolicitud campo,
        string valor,
        CancellationToken cancelacion
    )
    {
        Lanzar(Falla);
        if (Rechazo is { } rechazo)
        {
            Rechazo = null;
            return Task.FromResult<Rechazo?>(rechazo);
        }

        Identidad[campo] = valor;
        return Task.FromResult<Rechazo?>(null);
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

    public static readonly Guid IdLead = new("77777777-7777-7777-7777-777777777777");

    public List<Guid> Capturas { get; } = [];

    public Dictionary<Guid, LeadLeido> Leidos { get; } = [];

    public Task<LeadLeido> ObtenerAsync(Guid idLead, CancellationToken cancelacion) => Task.FromResult(Leidos[idLead]);

    public Task IniciarCapturaAsync(Guid idLead, CancellationToken cancelacion)
    {
        Capturas.Add(idLead);
        return Task.CompletedTask;
    }

    public List<string> Lineas { get; } = [];

    public Rechazo? RechazoLinea { get; set; }

    public Task<Rechazo?> ElegirLineaAsync(Guid idLead, string linea, CancellationToken cancelacion)
    {
        Lineas.Add(linea);
        var rechazo = RechazoLinea;
        RechazoLinea = null;
        return Task.FromResult(rechazo);
    }

    public Task<LeadRespuesta> RegistrarAsync(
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
        return Task.FromResult(new LeadRespuesta(IdLead, Numero));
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

    public Task<LineaCondiciones> ObtenerAsync(string codigo, CancellationToken cancelacion) =>
        Falla is null
            ? Task.FromResult(new LineaCondiciones(500, 20000, [12, 24], 0.16m, codigo))
            : Task.FromException<LineaCondiciones>(Falla);

    public List<CondicionSocio> CondicionesPedidas { get; } = [];

    public IReadOnlyList<string>? Requisitos { get; set; } = ["Cédula", "Planilla de luz"];

    public Task<IReadOnlyList<string>?> RequisitosAsync(
        string codigo,
        CondicionSocio condicion,
        CancellationToken cancelacion
    )
    {
        CondicionesPedidas.Add(condicion);
        return Task.FromResult(Requisitos);
    }

    public Task<IReadOnlyList<LineaOferta>> VigentesAsync(CancellationToken cancelacion) =>
        Falla is null
            ? Task.FromResult<IReadOnlyList<LineaOferta>>(Lineas)
            : Task.FromException<IReadOnlyList<LineaOferta>>(Falla);
}

/// <summary>
/// Como MS-06: guarda sus cinco datos y lee la identidad de MS-04. El dinero y el plazo solo se leen si empiezan
/// con un número.
/// </summary>
public sealed class SolicitudesDoble(ProspectosDoble prospectos) : ISolicitudes
{
    public List<(Guid Solicitud, Guid Lead, Guid Prospecto, string Linea)> Iniciadas { get; } = [];

    public Dictionary<CampoSolicitud, string> Datos { get; } = [];

    public List<DatoSolicitud> Registrados { get; } = [];

    public int Confirmaciones { get; private set; }

    public EstadoSolicitud Estado { get; set; } = EstadoSolicitud.EnCaptura;

    public Rechazo? RechazoInicio { get; set; }

    public string? Linea { get; private set; }

    public Guid? Elegida { get; set; }

    public List<Guid> Elecciones { get; } = [];

    public string? MotivoCambio { get; set; }

    public Rechazo? RechazoCambio { get; set; }

    public Task<SolicitudRespuesta?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Task.FromResult(Linea is null ? null : Respuesta());

    public Task<Contestacion<CambioLineaRespuesta>> CambiarLineaAsync(
        Guid idSolicitud,
        string linea,
        CancellationToken cancelacion
    )
    {
        if (RechazoCambio is { } rechazo)
        {
            RechazoCambio = null;
            return Task.FromResult(new Contestacion<CambioLineaRespuesta>(null, rechazo));
        }

        (Linea, Elegida) = (linea, null);
        return Task.FromResult(new Contestacion<CambioLineaRespuesta>(new(MotivoCambio)));
    }

    public Task ElegirAsync(Guid idSolicitud, Guid idSimulacion, CancellationToken cancelacion)
    {
        Elegida = idSimulacion;
        Elecciones.Add(idSimulacion);
        return Task.CompletedTask;
    }

    public Task<Contestacion<SolicitudRespuesta>> IniciarAsync(
        Guid idSolicitud,
        Guid idLead,
        Guid idProspecto,
        string linea,
        CancellationToken cancelacion
    )
    {
        if (RechazoInicio is { } rechazo)
        {
            RechazoInicio = null;
            return Task.FromResult(new Contestacion<SolicitudRespuesta>(null, rechazo));
        }

        Iniciadas.Add((idSolicitud, idLead, idProspecto, linea));
        Linea ??= linea;
        return Task.FromResult(new Contestacion<SolicitudRespuesta>(Respuesta()));
    }

    public Task<CampoSolicitud?> CampoPendienteAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Task.FromResult(Pendiente());

    public Task<RegistroRespuesta> RegistrarAsync(
        Guid idSolicitud,
        IReadOnlyList<DatoSolicitud> datos,
        CancellationToken cancelacion
    )
    {
        var errores = new List<ErrorDato>();
        foreach (var dato in datos)
        {
            Registrados.Add(dato);
            var numerico =
                dato.Campo is CampoSolicitud.Monto or CampoSolicitud.Plazo or CampoSolicitud.IngresosMensuales;
            if (numerico && !char.IsAsciiDigit(dato.Valor[0]))
            {
                errores.Add(new(dato.Campo, "Necesito el dato en números."));
            }
            else
            {
                Datos[dato.Campo] = dato.Valor;
            }
        }

        return Task.FromResult(new RegistroRespuesta(errores, Pendiente()));
    }

    public Task<string> ResumenAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Task.FromResult(
            string.Join('\n', Datos.Concat(prospectos.Identidad).Select(d => $"{ValorCls.De(d.Key)}: {d.Value}"))
        );

    public Task ConfirmarAsync(Guid idSolicitud, CancellationToken cancelacion)
    {
        Confirmaciones++;
        Estado = EstadoSolicitud.Confirmada;
        return Task.CompletedTask;
    }

    private SolicitudRespuesta Respuesta() =>
        new(
            Estado,
            LeadsDoble.IdLead,
            Linea ?? string.Empty,
            Numero(CampoSolicitud.Monto),
            (int?)Numero(CampoSolicitud.Plazo),
            Elegida
        );

    private decimal? Numero(CampoSolicitud campo) =>
        Datos.TryGetValue(campo, out var valor) ? decimal.Parse(valor, CultureInfo.InvariantCulture) : null;

    private CampoSolicitud? Pendiente() =>
        Enum.GetValues<CampoSolicitud>()
            .Where(c => !Datos.ContainsKey(c) && !prospectos.Identidad.ContainsKey(c))
            .Select(c => (CampoSolicitud?)c)
            .FirstOrDefault();
}

/// <summary>Como MS-07: repetir el identificador devuelve la guardada. La cuota es monto/plazo.</summary>
public sealed class SimulacionesDoble : ISimulaciones
{
    public List<SimulacionRespuesta> Guardadas { get; } = [];

    public Rechazo? Rechazo { get; set; }

    /// <summary>La que sugiere como alternativa; <c>null</c>: ninguna cabe.</summary>
    public (decimal Monto, int Plazo)? Alternativa { get; set; } = (3000, 24);

    public static SimulacionRespuesta Nueva(
        Guid id,
        string linea,
        decimal monto,
        int plazo,
        string origen = "COMPARADA"
    )
    {
        var cuota = Math.Round(monto / plazo, 2);
        return new(id, linea, origen, monto, plazo, 0.16m, cuota, 100, 0, 0, monto + 100);
    }

    public Task<IReadOnlyList<SimulacionRespuesta>> ListarAsync(Guid idSolicitud, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<SimulacionRespuesta>>([.. Guardadas]);

    public Task<Contestacion<SimulacionRespuesta>> CalcularAsync(
        Guid idSimulacion,
        Guid idSolicitud,
        string linea,
        decimal monto,
        int plazo,
        CancellationToken cancelacion
    )
    {
        if (Rechazo is { } rechazo)
        {
            Rechazo = null;
            return Task.FromResult(new Contestacion<SimulacionRespuesta>(null, rechazo));
        }

        var guardada = Guardadas.Find(s => s.IdSimulacion == idSimulacion);
        if (guardada is null)
        {
            guardada = Nueva(idSimulacion, linea, monto, plazo);
            Guardadas.Add(guardada);
        }

        return Task.FromResult(new Contestacion<SimulacionRespuesta>(guardada));
    }

    public Task<IReadOnlyList<CuotaRespuesta>> TablaAsync(Guid idSimulacion, CancellationToken cancelacion)
    {
        var s = Guardadas.Single(x => x.IdSimulacion == idSimulacion);
        return Task.FromResult<IReadOnlyList<CuotaRespuesta>>([
            .. Enumerable.Range(1, s.Plazo).Select(n => new CuotaRespuesta(n, s.CuotaMensual, s.CuotaMensual, 1, 0)),
        ]);
    }

    public Task<SimulacionRespuesta?> AlternativaAsync(
        Guid idBase,
        Guid idSimulacion,
        decimal capacidadPago,
        CancellationToken cancelacion
    )
    {
        if (Alternativa is not { } a)
        {
            return Task.FromResult<SimulacionRespuesta?>(null);
        }

        var guardada = Guardadas.Find(s => s.IdSimulacion == idSimulacion);
        if (guardada is null)
        {
            var linea = Guardadas.Single(s => s.IdSimulacion == idBase).Linea;
            guardada = Nueva(idSimulacion, linea, a.Monto, a.Plazo, "SUGERIDA");
            Guardadas.Add(guardada);
        }

        return Task.FromResult<SimulacionRespuesta?>(guardada);
    }
}

public sealed class PrecalificacionesDoble : IPrecalificaciones
{
    public PrecalificacionRespuesta Respuesta { get; set; } =
        new(ResultadoPrecalificacion.Apto, 500, "Tu cuota entra. Es preliminar y no vinculante.");

    public Rechazo? Rechazo { get; set; }

    public List<Guid> Pedidas { get; } = [];

    public Task<Contestacion<PrecalificacionRespuesta>> PrecalificarAsync(
        Guid idSolicitud,
        CancellationToken cancelacion
    )
    {
        Pedidas.Add(idSolicitud);
        return Task.FromResult(
            Rechazo is { } rechazo
                ? new Contestacion<PrecalificacionRespuesta>(null, rechazo)
                : new Contestacion<PrecalificacionRespuesta>(Respuesta)
        );
    }
}

/// <summary>Como MS-10: un horario, una cita; repetir el identificador devuelve la reservada.</summary>
public sealed class AgendaDoble : IAgenda
{
    /// <summary>10:00 y 11:00 en Ecuador.</summary>
    public static readonly DateTimeOffset Diez = new(2027, 1, 5, 15, 0, 0, TimeSpan.Zero);

    public static readonly DateTimeOffset Once = Diez.AddHours(1);

    public List<AgenciaRespuesta> Agencias { get; } = [new("LOJA", "Matriz Loja"), new("CATA", "Catamayo")];

    public Dictionary<string, List<DateTimeOffset>> Libres { get; } = new() { ["LOJA"] = [Diez, Once], ["CATA"] = [] };

    public Dictionary<Guid, (Guid Lead, CitaRespuesta Cita)> Citas { get; } = [];

    public Task<IReadOnlyList<AgenciaRespuesta>> AgenciasAsync(CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<AgenciaRespuesta>>([.. Agencias]);

    public Task<IReadOnlyList<DateTimeOffset>?> HorariosAsync(
        string agencia,
        DateTimeOffset desde,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<DateTimeOffset>?>(
            Libres.TryGetValue(agencia, out var libres) ? [.. libres] : null
        );

    public Task<Contestacion<CitaRespuesta>> ReservarAsync(
        Guid idCita,
        Guid idLead,
        string agencia,
        DateTimeOffset fechaHora,
        CancellationToken cancelacion
    )
    {
        if (Citas.TryGetValue(idCita, out var previa))
        {
            return Task.FromResult(new Contestacion<CitaRespuesta>(previa.Cita));
        }

        if (!Libres[agencia].Remove(fechaHora))
        {
            return Task.FromResult(
                new Contestacion<CitaRespuesta>(null, new("MS10.HORARIO_OCUPADO", "Ese horario ya está reservado."))
            );
        }

        var cita = new CitaRespuesta(agencia, fechaHora);
        Citas.Add(idCita, (idLead, cita));
        return Task.FromResult(new Contestacion<CitaRespuesta>(cita));
    }

    public List<Guid> Confirmadas { get; } = [];

    /// <summary>Lo que MS-10 respondería en vez de confirmar o reprogramar.</summary>
    public Rechazo? RechazoCita { get; set; }

    public Task<Contestacion<CitaRespuesta>> ConfirmarAsync(Guid idCita, CancellationToken cancelacion)
    {
        if (RechazoCita is { } rechazo)
        {
            return Task.FromResult(new Contestacion<CitaRespuesta>(null, rechazo));
        }

        Confirmadas.Add(idCita);
        return Task.FromResult(new Contestacion<CitaRespuesta>(Citas[idCita].Cita));
    }

    public Task<Contestacion<CitaRespuesta>> ReprogramarAsync(
        Guid idCita,
        DateTimeOffset fechaHora,
        CancellationToken cancelacion
    )
    {
        if (RechazoCita is { } rechazo)
        {
            return Task.FromResult(new Contestacion<CitaRespuesta>(null, rechazo));
        }

        var (lead, anterior) = Citas[idCita];
        if (anterior.FechaHora != fechaHora && !Libres[anterior.Agencia].Remove(fechaHora))
        {
            return Task.FromResult(
                new Contestacion<CitaRespuesta>(null, new("MS10.HORARIO_OCUPADO", "Ese horario ya está reservado."))
            );
        }

        var cita = new CitaRespuesta(anterior.Agencia, fechaHora);
        Citas[idCita] = (lead, cita);
        return Task.FromResult(new Contestacion<CitaRespuesta>(cita));
    }

    public Task<IReadOnlyList<CitaRespuesta>> CitasAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult<IReadOnlyList<CitaRespuesta>>([
            .. Citas.Values.Where(c => c.Lead == idLead).Select(c => c.Cita).OrderBy(c => c.FechaHora),
        ]);
}

/// <summary>El reloj real, salvo que la prueba lo fije.</summary>
public sealed class RelojDoble : TimeProvider
{
    public DateTimeOffset? Fijo { get; set; }

    public override DateTimeOffset GetUtcNow() => Fijo ?? base.GetUtcNow();
}
