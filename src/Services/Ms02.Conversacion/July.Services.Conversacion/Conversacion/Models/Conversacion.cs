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
        Version++;
    }

    public void MostrarAviso(string version)
    {
        VersionAviso = version;
        GuardarAvance(Pasos.Aviso);
    }

    public void ProponerLinea(string? linea, string necesidad)
    {
        LineaPropuesta = linea;
        Necesidad = Recortar(necesidad, LargoNecesidad);
        Version++;
    }

    public void RegistrarSeguimiento(string numero)
    {
        NumeroSeguimiento = numero;
        GuardarAvance(Pasos.Registrado);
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
