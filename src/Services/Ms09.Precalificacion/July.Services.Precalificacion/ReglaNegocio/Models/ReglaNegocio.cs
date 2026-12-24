using System.Globalization;
using July.Services.Shared.Dominio;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.Models;

public sealed class ReglaParametro(string clave, string valor)
{
    public string Clave { get; private set; } = clave;

    public string Valor { get; private set; } = valor;
}

/// <summary>CLS-01 <c>ReglaNegocio</c>, solo de tipo PRECALIFICACION. Publicada, solo cambia su vigencia.</summary>
public sealed class ReglaNegocio : Configuracion
{
    public const int LargoVersion = 20;
    public const int LargoClave = 60;
    public const int LargoValor = 200;

    private readonly List<ReglaParametro> _parametros = [];

    private ReglaNegocio() { }

    public Guid IdRegla { get; private set; }

    public TipoRegla Tipo { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }

    public IReadOnlyDictionary<string, string> Parametros => _parametros.ToDictionary(p => p.Clave, p => p.Valor);

    public decimal PorcentajeMaximoCuota => Numero("porcentajeMaximoCuota");

    public decimal UmbralRevision => Numero("umbralRevision");

    public int EdadMinima => (int)Numero("edadMinima");

    public int EdadMaxima => (int)Numero("edadMaxima");

    public static ReglaNegocio Publicar(
        Guid idRegla,
        string version,
        decimal porcentajeMaximoCuota,
        int edadMinima,
        int edadMaxima,
        decimal umbralRevision,
        Guid publicadoPor,
        DateTimeOffset ahora
    )
    {
        var regla = new ReglaNegocio
        {
            IdRegla = idRegla,
            Tipo = TipoRegla.Precalificacion,
            Version = version,
            Vigente = true,
            PublicadoPor = publicadoPor,
            PublicadoEn = ahora,
        };
        var c = CultureInfo.InvariantCulture;
        regla._parametros.AddRange([
            new("porcentajeMaximoCuota", porcentajeMaximoCuota.ToString(c)),
            new("edadMinima", edadMinima.ToString(c)),
            new("edadMaxima", edadMaxima.ToString(c)),
            new("umbralRevision", umbralRevision.ToString(c)),
        ]);
        return regla;
    }

    public void Retirar() => Vigente = false;

    private decimal Numero(string clave) =>
        decimal.Parse(_parametros.Single(p => p.Clave == clave).Valor, CultureInfo.InvariantCulture);
}
