using System.Globalization;
using July.Services.Shared.Dominio;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Catalogo.Models;

public enum TipoRequisito
{
    Linea,
    Afiliacion,
}

public sealed record DatosLinea(
    string Nombre,
    decimal MontoMinimo,
    decimal MontoMaximo,
    IReadOnlyList<int> Plazos,
    IReadOnlyList<string> PalabrasClave,
    IReadOnlyList<string> Requisitos,
    IReadOnlyList<string> RequisitosAfiliacion,
    decimal SeguroTasaMensual,
    decimal CargosFijos
);

/// <summary>Identidad de la línea (tabla <c>linea_credito</c>).</summary>
public sealed class Linea(string codigo)
{
    public string Codigo { get; private set; } = codigo;
}

public sealed class LineaPlazo(int meses)
{
    public int Meses { get; private set; } = meses;
}

public sealed class LineaPalabraClave(string palabra)
{
    public string Palabra { get; private set; } = palabra;
}

public sealed class LineaRequisito(TipoRequisito tipo, int orden, string descripcion)
{
    public TipoRequisito Tipo { get; private set; } = tipo;

    public int Orden { get; private set; } = orden;

    public string Descripcion { get; private set; } = descripcion;
}

/// <summary>Una versión de CLS-01 <c>LineaCredito</c>. Publicada, solo cambia su vigencia.</summary>
public sealed class LineaCredito : Configuracion
{
    public const int LargoCodigo = 20;
    public const int LargoNombre = 120;
    public const int LargoPalabra = 60;
    public const int LargoRequisito = 200;
    public const int LargoVersion = 20;

    private readonly List<LineaPlazo> _plazos = [];
    private readonly List<LineaPalabraClave> _palabras = [];
    private readonly List<LineaRequisito> _requisitos = [];

    private LineaCredito() { }

    public Guid IdLineaVersion { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    /// <summary>Fracción anual (0.1600), copiada de la tasa aprobada.</summary>
    public decimal Tasa { get; private set; }

    public decimal MontoMinimo { get; private set; }

    public decimal MontoMaximo { get; private set; }

    public decimal SeguroTasaMensual { get; private set; }

    public decimal CargosFijos { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }

    public IReadOnlyList<int> Plazos => [.. _plazos.Select(p => p.Meses).Order()];

    public IReadOnlyList<string> PalabrasClave => [.. _palabras.Select(p => p.Palabra).Order(StringComparer.Ordinal)];

    public IReadOnlyList<string> Requisitos => De(TipoRequisito.Linea);

    public IReadOnlyList<string> RequisitosAfiliacion => De(TipoRequisito.Afiliacion);

    public static LineaCredito Publicar(
        Guid idLineaVersion,
        string codigo,
        string version,
        decimal tasa,
        DatosLinea datos,
        Guid publicadoPor,
        DateTimeOffset ahora
    )
    {
        ArgumentNullException.ThrowIfNull(datos);
        var linea = new LineaCredito
        {
            IdLineaVersion = idLineaVersion,
            Codigo = codigo,
            Version = version,
            Vigente = true,
            PublicadoPor = publicadoPor,
            PublicadoEn = ahora,
            Tasa = tasa,
            Nombre = datos.Nombre,
            MontoMinimo = datos.MontoMinimo,
            MontoMaximo = datos.MontoMaximo,
            SeguroTasaMensual = datos.SeguroTasaMensual,
            CargosFijos = datos.CargosFijos,
        };
        linea._plazos.AddRange(datos.Plazos.Select(p => new LineaPlazo(p)));
        linea._palabras.AddRange(datos.PalabrasClave.Select(p => new LineaPalabraClave(p)));
        linea._requisitos.AddRange(Filas(TipoRequisito.Linea, datos.Requisitos));
        linea._requisitos.AddRange(Filas(TipoRequisito.Afiliacion, datos.RequisitosAfiliacion));
        return linea;
    }

    /// <summary>La versión que la sustituye cuando cambia la tasa: copia todo lo demás.</summary>
    public LineaCredito ConTasa(
        Guid idLineaVersion,
        string version,
        decimal tasa,
        Guid publicadoPor,
        DateTimeOffset ahora
    ) =>
        Publicar(
            idLineaVersion,
            Codigo,
            version,
            tasa,
            new(
                Nombre,
                MontoMinimo,
                MontoMaximo,
                Plazos,
                PalabrasClave,
                Requisitos,
                RequisitosAfiliacion,
                SeguroTasaMensual,
                CargosFijos
            ),
            publicadoPor,
            ahora
        );

    public void Retirar() => Vigente = false;

    /// <summary>Si es la publicación que pide una petición repetida (la tasa no la elige quien publica).</summary>
    public bool Coincide(string codigo, DatosLinea datos, Guid publicadoPor)
    {
        ArgumentNullException.ThrowIfNull(datos);
        return Codigo == codigo
            && PublicadoPor == publicadoPor
            && Nombre == datos.Nombre
            && MontoMinimo == datos.MontoMinimo
            && MontoMaximo == datos.MontoMaximo
            && SeguroTasaMensual == datos.SeguroTasaMensual
            && CargosFijos == datos.CargosFijos
            && Plazos.SequenceEqual(datos.Plazos.Order())
            && PalabrasClave.SequenceEqual(datos.PalabrasClave.Order(StringComparer.Ordinal))
            && Requisitos.SequenceEqual(datos.Requisitos)
            && RequisitosAfiliacion.SequenceEqual(datos.RequisitosAfiliacion);
    }

    /// <summary>CLS-01 <c>validarCondiciones</c>: el texto que July muestra, o <c>null</c> si vale.</summary>
    public string? ValidarCondiciones(decimal monto, int? plazo)
    {
        if (monto < MontoMinimo || monto > MontoMaximo)
        {
            return $"El monto para {Nombre} va de {Dinero(MontoMinimo)} a {Dinero(MontoMaximo)} dólares.";
        }

        var plazos = Plazos;
        if (plazo is null || plazos.Contains(plazo.Value))
        {
            return null;
        }

        return plazos.Count == 1
            ? $"El plazo para {Nombre} es de {plazos[0]} meses."
            : $"Los plazos para {Nombre} son {string.Join(", ", plazos.SkipLast(1))} y {plazos[^1]} meses.";
    }

    /// <summary>CLS-01 <c>requisitosPara</c>: quien no consta como socio suma los de afiliación.</summary>
    public IReadOnlyList<string> RequisitosPara(CondicionSocio condicion) =>
        condicion == CondicionSocio.Socio ? Requisitos : [.. Requisitos, .. RequisitosAfiliacion];

    private static string Dinero(decimal monto) =>
        monto.ToString(monto % 1 == 0 ? "0" : "0.00", CultureInfo.InvariantCulture);

    private static IEnumerable<LineaRequisito> Filas(TipoRequisito tipo, IReadOnlyList<string> descripciones) =>
        descripciones.Select((d, i) => new LineaRequisito(tipo, i + 1, d));

    private IReadOnlyList<string> De(TipoRequisito tipo) =>
        [.. _requisitos.Where(r => r.Tipo == tipo).OrderBy(r => r.Orden).Select(r => r.Descripcion)];
}
