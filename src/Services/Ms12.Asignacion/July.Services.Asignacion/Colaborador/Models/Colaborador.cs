using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Models;

/// <summary>CLS-01 <c>Colaborador</c> (tabla de DAT-02). Su id es el <c>sub</c> de su token.</summary>
public class Colaborador
{
    public const int LargoNombre = 150;
    public const int LargoAgencia = 10;
    public const int LargoCorreo = 254;

    public Colaborador(Guid idColaborador, RolColaborador rol)
    {
        IdColaborador = idColaborador;
        Rol = rol;
    }

    protected Colaborador() { }

    public Guid IdColaborador { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public RolColaborador Rol { get; private set; }

    /// <summary>Obligatoria para asesores y personal de agencia.</summary>
    public string? Agencia { get; private set; }

    public string Correo { get; private set; } = string.Empty;

    /// <summary>Índice ciego del correo: cifrado no se puede comparar y debe seguir siendo único.</summary>
    public byte[] CorreoIndice { get; private set; } = [];

    public static bool ExigeAgencia(RolColaborador rol) => rol is RolColaborador.Asesor or RolColaborador.Agencia;

    /// <summary>Un asesor lleva además líneas y disponibilidad: no se pasa de un tipo al otro.</summary>
    public bool Admite(RolColaborador rol) => (this is AsesorComercial) == (rol == RolColaborador.Asesor);

    public void Actualizar(string nombre, RolColaborador rol, string? agencia, string correo, byte[] correoIndice)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        ArgumentException.ThrowIfNullOrWhiteSpace(correo);
        if (!Admite(rol) || (ExigeAgencia(rol) && string.IsNullOrWhiteSpace(agencia)))
        {
            throw new ArgumentException("El rol no admite esos datos.", nameof(rol));
        }

        (Nombre, Rol, Agencia, Correo, CorreoIndice) = (nombre, rol, agencia, correo, correoIndice);
    }
}

public sealed class AsesorLinea(string lineaCodigo)
{
    public string LineaCodigo { get; private set; } = lineaCodigo;
}

/// <summary>CLS-01 <c>AsesorComercial</c>: un colaborador que recibe leads.</summary>
public sealed class AsesorComercial : Colaborador
{
    public const int LargoLinea = 20;

    private readonly List<AsesorLinea> _lineas = [];

    public AsesorComercial(Guid idColaborador)
        : base(idColaborador, RolColaborador.Asesor) { }

    private AsesorComercial() { }

    public bool Disponible { get; private set; }

    /// <summary>
    /// Sube con cada cambio y con cada lead que recibe: dos asignaciones a la vez no pasan de la carga máxima.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>CLS-01 <c>productos</c>: los códigos de línea que atiende.</summary>
    public IReadOnlyList<string> Productos => [.. _lineas.Select(l => l.LineaCodigo).Order(StringComparer.Ordinal)];

    public void AtenderLineas(IReadOnlyCollection<string> lineas)
    {
        ArgumentNullException.ThrowIfNull(lineas);
        _lineas.RemoveAll(l => !lineas.Contains(l.LineaCodigo));
        _lineas.AddRange(
            lineas.Distinct().Where(c => _lineas.TrueForAll(l => l.LineaCodigo != c)).Select(c => new AsesorLinea(c))
        );
        Version++;
    }

    public void MarcarDisponibilidad(bool disponible)
    {
        Disponible = disponible;
        Version++;
    }

    /// <summary>Recibe un lead: ver <see cref="Version"/>.</summary>
    public void OcuparCupo() => Version++;
}
