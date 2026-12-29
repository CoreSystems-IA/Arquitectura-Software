using System.Globalization;
using July.Services.Shared.Dominio;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Entrega.Models;

public sealed class ReglaParametro(string clave, string valor)
{
    public string Clave { get; private set; } = clave;

    public string Valor { get; private set; } = valor;
}

/// <summary>CLS-01 <c>ReglaNegocio</c>, solo de tipo PRIORIDAD. Publicada, solo cambia su vigencia.</summary>
public sealed class ReglaNegocio : Configuracion
{
    public const int LargoVersion = 20;
    public const int LargoClave = 60;
    public const int LargoValor = 200;
    public const int MaximoReactivaciones = 10;

    private const string Caliente = "caliente";
    private const string Tibio = "tibio";
    private const string Reactivaciones = "maxReactivaciones";
    private const string ConCita = "+CITA";

    private readonly List<ReglaParametro> _parametros = [];

    private ReglaNegocio() { }

    public Guid IdRegla { get; private set; }

    public TipoRegla Tipo { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }

    public IReadOnlyDictionary<string, string> Parametros => _parametros.ToDictionary(p => p.Clave, p => p.Valor);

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
            throw new ArgumentException("Los criterios de prioridad no son válidos.", nameof(parametros));
        }

        var regla = new ReglaNegocio
        {
            IdRegla = idRegla,
            Tipo = TipoRegla.Prioridad,
            Version = version,
            Vigente = true,
            PublicadoPor = publicadoPor,
            PublicadoEn = ahora,
        };
        regla._parametros.AddRange(parametros.Select(p => new ReglaParametro(p.Key, p.Value)));
        return regla;
    }

    /// <summary>
    /// Exactamente <c>caliente</c>, <c>tibio</c> y <c>maxReactivaciones</c> (0 a 10). Una condición es una lista
    /// por comas de resultados de la precalificación, cada uno con <c>+CITA</c> opcional.
    /// </summary>
    public static bool Valida(IReadOnlyDictionary<string, string>? parametros) =>
        parametros is { Count: 3 }
        && parametros.TryGetValue(Caliente, out var caliente)
        && parametros.TryGetValue(Tibio, out var tibio)
        && parametros.TryGetValue(Reactivaciones, out var maximo)
        && EsCondicion(caliente)
        && EsCondicion(tibio)
        && int.TryParse(maximo, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
        && n <= MaximoReactivaciones;

    /// <summary>Se evalúa en orden: caliente, tibio y, el resto, frío.</summary>
    public Prioridad Calcular(ResultadoPrecalificacion resultado, bool conCita)
    {
        if (Cumple(Caliente, resultado, conCita))
        {
            return Prioridad.Caliente;
        }

        return Cumple(Tibio, resultado, conCita) ? Prioridad.Tibio : Prioridad.Frio;
    }

    public void Retirar() => Vigente = false;

    private static bool EsCondicion(string? condicion) =>
        condicion is { Length: > 0 and <= LargoValor }
        && condicion
            .Split(',')
            .All(parte =>
            {
                var resultado = parte.EndsWith(ConCita, StringComparison.Ordinal) ? parte[..^ConCita.Length] : parte;
                return Enum.GetValues<ResultadoPrecalificacion>().Any(r => ValorCls.De(r) == resultado);
            });

    private bool Cumple(string clave, ResultadoPrecalificacion resultado, bool conCita)
    {
        var texto = ValorCls.De(resultado);
        return _parametros
            .Single(p => p.Clave == clave)
            .Valor.Split(',')
            .Any(parte => parte == texto || (conCita && parte == texto + ConCita));
    }
}
