using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Models;

/// <summary>Valores de <c>ultimo_paso</c>: el paso de CU-08 en el que July espera.</summary>
public static class Pasos
{
    public const string Inicio = "1·5";
    public const string Aviso = "1·18";
    public const string Menu = "1·24";
    public const string MenuBasico = "1·24e";
    public const string ConfirmarLinea = "1·28";
    public const string ElegirLinea = "1·28g";
    public const string Traspasada = "1·28f";
    public const string Derivada = "1·26f";
    public const string Registrado = "1·34";
    public const string Retirado = "1·37k";

    // Flujo 2.
    public const string Condiciones = "2·6";
    public const string Identidad = "2·14";
    public const string DatosSocio = "2·14a";
    public const string Ingresos = "2·24";
    public const string Resumen = "2·30";
    public const string Correccion = "2·31d";
    public const string Confirmada = "2·36";
    public const string Simulada = "2·42";
    public const string OtroEscenario = "2·45";
    public const string Comparacion = "2·48";
    public const string Elegida = "2·52";
    public const string Lineas = "2·56";
    public const string LineaCambiada = "2·60";
    public const string Resultado = "2·72";
    public const string NoApto = "2·74l";
    public const string Documentos = "2·76";
    public const string Agencias = "2·77";
    public const string Horarios = "2·80";
    public const string CitaReservada = "2·86";

    // Flujo 3: van en PasoCita y no tocan el avance, así valen también en DERIVADA.
    public const string CitaPorConfirmar = "3·31";
    public const string CitaAgencias = "3·33g";
    public const string CitaHorarios = "3·34g";

    /// <summary>
    /// Donde July espera una respuesta y por eso corre el plazo (A5). Ni 1·26f (espera a un asesor) ni 2·86 (fin).
    /// </summary>
    public static readonly string[] EsperanRespuesta =
    [
        Menu,
        ConfirmarLinea,
        ElegirLinea,
        Registrado,
        Condiciones,
        Identidad,
        DatosSocio,
        Ingresos,
        Resumen,
        Correccion,
        Confirmada,
        Simulada,
        OtroEscenario,
        Comparacion,
        Elegida,
        Lineas,
        LineaCambiada,
        Resultado,
        NoApto,
        Documentos,
        Agencias,
        Horarios,
    ];

    public static bool EsFlujoDos(string paso) => paso.StartsWith("2·", StringComparison.Ordinal);
}

/// <summary>CLS-01 <c>Conversacion</c>. <c>Version</c> impide que dos réplicas decidan sobre el mismo estado.</summary>
public sealed class Conversacion
{
    public const int LargoNecesidad = 2000;
    public const int LargoEtiqueta = 120;

    private readonly List<Mensaje> _historial = [];

    private Conversacion() { }

    public Guid IdConversacion { get; private set; }

    public Guid IdProspecto { get; private set; }

    public TipoCanal Canal { get; private set; }

    public string? CampanaEtiqueta { get; private set; }

    public string? CampanaCodigo { get; private set; }

    /// <summary>Huella SHA-256 del token de sesión (solo web).</summary>
    public byte[]? TokenSesionHash { get; private set; }

    public EstadoConversacion Estado { get; private set; }

    public string UltimoPaso { get; private set; } = Pasos.Inicio;

    public DateTimeOffset FechaUltimaActividad { get; private set; }

    public Guid? IdAsesorAsignado { get; private set; }

    public DateTimeOffset AbiertaEn { get; private set; }

    public string? LineaPropuesta { get; private set; }

    public string? Necesidad { get; private set; }

    public string? NumeroSeguimiento { get; private set; }

    public string? VersionAviso { get; private set; }

    public long Version { get; private set; }

    /// <summary>
    /// El dato que July espera: el que pidió (2·6, 2·14, 2·24) o el que se corrige (2·31d). Se guarda para que un
    /// reintento del mismo mensaje no lo registre en otro campo.
    /// </summary>
    public CampoSolicitud? CampoPorCorregir { get; private set; }

    /// <summary>La agencia de la que se ofrecen horarios (2·80).</summary>
    public string? AgenciaPropuesta { get; private set; }

    /// <summary>La cita que el último recordatorio pidió confirmar.</summary>
    public Guid? IdCitaPorConfirmar { get; private set; }

    /// <summary>Qué espera July sobre esa cita (<c>3·…</c>); <c>null</c>, nada.</summary>
    public string? PasoCita { get; private set; }

    public IReadOnlyList<Mensaje> Historial => _historial;

    public static Conversacion Abrir(
        Guid idProspecto,
        TipoCanal canal,
        byte[]? tokenSesionHash,
        DateTimeOffset ahora
    ) =>
        new()
        {
            IdConversacion = Guid.CreateVersion7(),
            IdProspecto = idProspecto,
            Canal = canal,
            TokenSesionHash = canal == TipoCanal.Web ? tokenSesionHash : null,
            Estado = EstadoConversacion.Activa,
            AbiertaEn = ahora,
            FechaUltimaActividad = ahora,
        };

    public Conversacion RegistrarMensaje(Mensaje mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        mensaje.IdConversacion = IdConversacion;
        _historial.Add(mensaje);
        if (mensaje.FechaHora > FechaUltimaActividad)
        {
            FechaUltimaActividad = mensaje.FechaHora;
        }

        Version++;
        return this;
    }

    /// <summary>La campaña llega de MS-01 en dos partes (PROPUESTA B-06); ambas nulas son origen directo.</summary>
    public void EtiquetarOrigen(string? etiqueta, string? codigo)
    {
        CampanaEtiqueta = Recortar(etiqueta, LargoEtiqueta);
        CampanaCodigo = CampanaEtiqueta is null ? null : codigo;
        Version++;
    }

    public void GuardarAvance(string paso)
    {
        UltimoPaso = paso;
        CampoPorCorregir = null;
        Version++;
    }

    public void Esperar(string paso, CampoSolicitud campo)
    {
        GuardarAvance(paso);
        CampoPorCorregir = campo;
    }

    public void MostrarAviso(string version)
    {
        VersionAviso = version;
        GuardarAvance(Pasos.Aviso);
    }

    public void ProponerLinea(string? linea, string necesidad)
    {
        // Con el lead registrado son las suyas: el flujo 2 las usa.
        if (NumeroSeguimiento is not null)
        {
            return;
        }

        LineaPropuesta = linea;
        Necesidad = Recortar(necesidad, LargoNecesidad);
        Version++;
    }

    /// <summary>A8: con el lead registrado solo cambia por aquí, cuando MS-05 ya la aceptó.</summary>
    public void CambiarLinea(string linea)
    {
        LineaPropuesta = linea;
        Version++;
    }

    public void ProponerAgencia(string codigo)
    {
        AgenciaPropuesta = codigo;
        Version++;
    }

    public void EsperarConfirmacion(Guid idCita)
    {
        (IdCitaPorConfirmar, PasoCita) = (idCita, Pasos.CitaPorConfirmar);
        Version++;
    }

    /// <summary>A7: eligiendo agencia u horario.</summary>
    public void CambiarCita(string paso)
    {
        PasoCita = paso;
        Version++;
    }

    public void CerrarCita()
    {
        (IdCitaPorConfirmar, PasoCita) = (null, null);
        Version++;
    }

    /// <summary>Paso 51: el lead terminó. Lo siguiente que escriba el prospecto abre otra conversación.</summary>
    public void Cerrar()
    {
        if (Estado == EstadoConversacion.Cerrada)
        {
            return;
        }

        Estado = EstadoConversacion.Cerrada;
        CerrarCita();
    }

    public void RegistrarSeguimiento(string numero)
    {
        NumeroSeguimiento = numero;
        GuardarAvance(Pasos.Registrado);
    }

    /// <summary>Activa, esperando respuesta y sin actividad desde antes del límite.</summary>
    public bool Vencida(DateTimeOffset limite) =>
        Estado == EstadoConversacion.Activa
        && FechaUltimaActividad <= limite
        && Pasos.EsperanRespuesta.Contains(UltimoPaso);

    /// <summary>A5, paso 25e. No toca el avance: al volver se sigue desde ahí.</summary>
    public void MarcarAbandonada()
    {
        Estado = EstadoConversacion.Abandonada;
        Version++;
    }

    /// <summary>Paso 32e. Devuelve el último paso guardado.</summary>
    public string Retomar()
    {
        Estado = EstadoConversacion.Activa;
        Version++;
        return UltimoPaso;
    }

    public void Traspasar(Guid asesor)
    {
        IdAsesorAsignado = asesor;
        Estado = EstadoConversacion.Derivada;
        Version++;
    }

    private static string? Recortar(string? texto, int largo) =>
        texto is null || texto.Length <= largo ? texto : texto[..largo];
}
