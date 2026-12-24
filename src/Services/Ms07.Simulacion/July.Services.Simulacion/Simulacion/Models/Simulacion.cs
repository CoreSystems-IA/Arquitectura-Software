using July.Services.Simulaciones.ValueObjects;

namespace July.Services.Simulaciones.Models;

/// <summary>CLS-01 <c>Simulacion</c>. Sistema francés, todo en <c>decimal</c>.</summary>
public sealed class Simulacion
{
    public const int LargoLinea = 20;
    public const int LargoVersion = 20;
    private const decimal Multiplo = 50m;

    private Simulacion() { }

    public Guid IdSimulacion { get; private set; }

    public Guid IdSolicitud { get; private set; }

    public Guid IdLineaVersion { get; private set; }

    public string LineaCodigo { get; private set; } = string.Empty;

    public string LineaVersion { get; private set; } = string.Empty;

    public OrigenSimulacion Origen { get; private set; }

    public decimal Monto { get; private set; }

    public int Plazo { get; private set; }

    /// <summary>Fracción anual, copiada de la línea: es la que vio el prospecto.</summary>
    public decimal Tasa { get; private set; }

    public decimal CuotaMensual { get; private set; }

    public decimal Intereses { get; private set; }

    public decimal Seguros { get; private set; }

    public decimal Cargos { get; private set; }

    public decimal TotalPagar { get; private set; }

    public DateTimeOffset CalculadaEn { get; private set; }

    /// <summary>Quien llama ya comprobó que el monto y el plazo caben en la línea (MS-08).</summary>
    public static Simulacion Calcular(
        Guid idSimulacion,
        Guid idSolicitud,
        LineaVigente linea,
        decimal monto,
        int plazo,
        OrigenSimulacion origen,
        DateTimeOffset ahora
    )
    {
        ArgumentNullException.ThrowIfNull(linea);
        var simulacion = new Simulacion
        {
            IdSimulacion = idSimulacion,
            IdSolicitud = idSolicitud,
            IdLineaVersion = linea.IdLineaVersion,
            LineaCodigo = linea.Codigo,
            LineaVersion = linea.Version,
            Origen = origen,
            Monto = monto,
            Plazo = plazo,
            Tasa = linea.Tasa,
            CuotaMensual = CuotaDe(monto, linea.Tasa, plazo),
            Seguros = Redondear(monto * linea.SeguroTasaMensual * plazo),
            Cargos = linea.CargosFijos,
            CalculadaEn = ahora,
        };

        // La suma de la tabla, no cuota × plazo: así el total es lo que de verdad se paga.
        simulacion.Intereses = simulacion.GenerarTablaAmortizacion().Sum(c => c.Interes);
        simulacion.TotalPagar = monto + simulacion.Intereses + simulacion.Seguros + simulacion.Cargos;
        return simulacion;
    }

    /// <summary>No se guarda: sale de lo guardado. La última cuota paga todo el saldo.</summary>
    public IReadOnlyList<Cuota> GenerarTablaAmortizacion()
    {
        var i = Tasa / 12m;
        var saldo = Monto;
        var tabla = new List<Cuota>(Plazo);
        for (var numero = 1; numero <= Plazo; numero++)
        {
            var interes = Redondear(saldo * i);

            // En montos diminutos el redondeo de la cuota agota el saldo antes del final.
            var capital = numero == Plazo ? saldo : Math.Min(CuotaMensual - interes, saldo);
            saldo -= capital;
            tabla.Add(new(numero, capital + interes, capital, interes, saldo));
        }

        return tabla;
    }

    /// <summary>
    /// Flujo 2, paso 72l: el primer plazo mayor con el mismo monto cuya cuota quepa; si no, el plazo máximo y el
    /// mayor monto múltiplo de 50 que quepa. <c>null</c> si ninguna cabe.
    /// </summary>
    public Simulacion? SugerirAlternativa(
        decimal capacidadPago,
        LineaVigente linea,
        Guid idSimulacion,
        DateTimeOffset ahora
    )
    {
        ArgumentNullException.ThrowIfNull(linea);
        Simulacion Nueva(decimal monto, int plazo) =>
            Calcular(idSimulacion, IdSolicitud, linea, monto, plazo, OrigenSimulacion.Sugerida, ahora);
        bool Cabe(decimal monto, int plazo) => CuotaDe(monto, linea.Tasa, plazo) <= capacidadPago;

        if (Monto >= linea.MontoMinimo && Monto <= linea.MontoMaximo)
        {
            foreach (var plazo in linea.Plazos.Where(p => p > Plazo).Order())
            {
                if (Cabe(Monto, plazo))
                {
                    return Nueva(Monto, plazo);
                }
            }
        }

        // La cuota crece con el monto: búsqueda binaria sobre los múltiplos de 50.
        var maximo = linea.Plazos.Max();
        var bajo = Math.Ceiling(linea.MontoMinimo / Multiplo);
        var alto = Math.Floor(Math.Min(Monto, linea.MontoMaximo) / Multiplo);
        decimal? mejor = null;
        while (bajo <= alto)
        {
            var medio = Math.Floor((bajo + alto) / 2);
            if (Cabe(medio * Multiplo, maximo))
            {
                (mejor, bajo) = (medio * Multiplo, medio + 1);
            }
            else
            {
                alto = medio - 1;
            }
        }

        return mejor is { } cabe ? Nueva(cabe, maximo) : null;
    }

    /// <summary>monto·i / (1-(1+i)^-n); sin interés, monto/plazo. Nunca menos de un centavo.</summary>
    private static decimal CuotaDe(decimal monto, decimal tasa, int plazo)
    {
        var i = tasa / 12m;
        var cuota = monto / plazo;
        if (i != 0)
        {
            // (1+i)^-n dividiendo n veces: (1+i)^n desborda decimal en plazos muy largos.
            var descuento = 1m;
            for (var n = 0; n < plazo; n++)
            {
                descuento /= 1 + i;
            }

            cuota = monto * i / (1 - descuento);
        }

        return Math.Max(Redondear(cuota), 0.01m);
    }

    private static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
