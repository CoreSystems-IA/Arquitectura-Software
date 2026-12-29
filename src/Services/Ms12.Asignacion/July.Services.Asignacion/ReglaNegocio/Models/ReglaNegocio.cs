using System.Globalization;
using July.Services.Shared.Dominio;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Models;

public sealed class ReglaParametro(string clave, string valor)
{
    public string Clave { get; private set; } = clave;

    public string Valor { get; private set; } = valor;
}

/// <summary>CLS-01 <c>ReglaNegocio</c>, solo de tipo ENRUTAMIENTO. Publicada, solo cambia su vigencia.</summary>
public sealed class ReglaNegocio : Configuracion
{
    public const int LargoVersion = 20;
    public const int LargoClave = 60;
    public const int LargoValor = 200;
    public const int MaximaCarga = 100;

    /// <summary>En minutos: una semana.</summary>
    public const int MaximoPlazo = 10080;

    private const string Carga = "cargaMaxima";
    private const string Plazo = "plazoAtencion";

    private readonly List<ReglaParametro> _parametros = [];

    private ReglaNegocio() { }

    public Guid IdRegla { get; private set; }

    public TipoRegla Tipo { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }

    public IReadOnlyDictionary<string, string> Parametros => _parametros.ToDictionary(p => p.Clave, p => p.Valor);

    public int CargaMaxima => Numero(Carga);

    public TimeSpan PlazoAtencion => TimeSpan.FromMinutes(Numero(Plazo));

    public static ReglaNegocio Publicar(
        Guid idRegla,
        string version,
        IReadOnlyDictionary<string, string> parametros,
        Guid publicadoPor,
        DateTimeOffset ahora
    )
    {
        ArgumentNullException.ThrowIfNull(parametros);
        if (!Valida(parametros))
        {
            throw new ArgumentException("Las reglas de enrutamiento no son válidas.", nameof(parametros));
        }

        var regla = new ReglaNegocio
        {
            IdRegla = idRegla,
            Tipo = TipoRegla.Enrutamiento,
            Version = version,
            Vigente = true,
            PublicadoPor = publicadoPor,
            PublicadoEn = ahora,
        };
        regla._parametros.AddRange(parametros.Select(p => new ReglaParametro(p.Key, p.Value)));
        return regla;
    }

    /// <summary>Exactamente <c>cargaMaxima</c> y <c>plazoAtencion</c> (minutos).</summary>
    public static bool Valida(IReadOnlyDictionary<string, string>? parametros) =>
        parametros is { Count: 2 }
        && parametros.TryGetValue(Carga, out var carga)
        && parametros.TryGetValue(Plazo, out var plazo)
        && EnRango(carga, MaximaCarga)
        && EnRango(plazo, MaximoPlazo);

    public void Retirar() => Vigente = false;

    private static bool EnRango(string? texto, int maximo) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= maximo;

    private int Numero(string clave) =>
        int.Parse(_parametros.Single(p => p.Clave == clave).Valor, CultureInfo.InvariantCulture);
}
