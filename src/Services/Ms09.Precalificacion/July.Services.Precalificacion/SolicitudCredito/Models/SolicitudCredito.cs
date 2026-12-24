using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Precalificaciones.Models;

/// <summary>
/// CLS-01 <c>SolicitudCredito</c>, lo que hace falta para decidir (CU-08 flujo 2, pasos 68 a 72). Sin modelo de
/// lenguaje (DA-05) y sin guardar: quien guarda el resultado es MS-06.
/// </summary>
public sealed class SolicitudCredito(
    Guid idSolicitud,
    Guid idSimulacion,
    decimal ingresosMensuales,
    decimal cuotaMensual,
    int? edad,
    CondicionSocio condicionSocio
)
{
    private static readonly NumberFormatInfo FormatoDinero = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
    };

    private bool _fueraDeEdad;

    public Guid IdSolicitud { get; } = idSolicitud;

    public Guid IdSimulacion { get; } = idSimulacion;

    public ResultadoPrecalificacion? Resultado { get; private set; }

    public decimal CapacidadPago { get; private set; }

    public bool ResultadoCondicionado { get; private set; }

    public IReadOnlyList<string> Factores { get; private set; } = [];

    public string? VersionReglas { get; private set; }

    public string? NumeroCasoRevision { get; private set; }

    public ResultadoPrecalificacion Precalificar(ReglaNegocio reglas)
    {
        ArgumentNullException.ThrowIfNull(reglas);
        CapacidadPago = decimal.Round(
            ingresosMensuales * reglas.PorcentajeMaximoCuota,
            2,
            MidpointRounding.AwayFromZero
        );
        _fueraDeEdad = edad < reglas.EdadMinima || edad > reglas.EdadMaxima;
        ResultadoCondicionado = edad is null || condicionSocio == CondicionSocio.PorVerificar;
        VersionReglas = reglas.Version;

        var factores = new List<string>();
        if (_fueraDeEdad)
        {
            factores.Add(
                $"La edad registrada está fuera del rango permitido ({reglas.EdadMinima} a {reglas.EdadMaxima} años)."
            );
        }

        factores.Add($"Cuota de {Dinero(cuotaMensual)} frente a una capacidad de pago de {Dinero(CapacidadPago)}.");

        // Sin repetir su texto: los factores viajan en un evento.
        factores.Add("Se tomó en cuenta la actividad económica que declaraste.");
        factores.Add(
            condicionSocio switch
            {
                CondicionSocio.Socio => "Ya eres socio de la cooperativa.",
                CondicionSocio.NoSocio => "Aún no eres socio: el crédito incluye afiliarte.",
                _ => "Falta verificar si eres socio: el resultado queda condicionado.",
            }
        );
        if (edad is null)
        {
            factores.Add("No tenemos tu edad registrada: el resultado queda condicionado.");
        }

        Factores = factores;
        var resultado = ResultadoPrecalificacion.NoApto;
        if (!_fueraDeEdad && cuotaMensual <= CapacidadPago)
        {
            resultado =
                cuotaMensual <= CapacidadPago * reglas.UmbralRevision
                    ? ResultadoPrecalificacion.Apto
                    : ResultadoPrecalificacion.ARevisar;
        }

        Resultado = resultado;
        return resultado;
    }

    public string ExplicarResultado()
    {
        var motivo = Resultado switch
        {
            ResultadoPrecalificacion.Apto => "Tu cuota entra con holgura en tu capacidad de pago.",
            ResultadoPrecalificacion.ARevisar => "Tu cuota está cerca del límite de tu capacidad de pago.",
            ResultadoPrecalificacion.NoApto when _fueraDeEdad => "Tu edad está fuera del rango permitido.",
            ResultadoPrecalificacion.NoApto => "Con este monto y plazo la cuota supera tu capacidad de pago.",
            _ => throw new InvalidOperationException("Falta precalificar."),
        };
        return string.Join(
            '\n',
            [motivo, .. Factores, "Es un resultado preliminar y no vinculante: la decisión la toma la cooperativa."]
        );
    }

    /// <summary>Paso 70k. El número se deriva de lo decidido: repetir devuelve el mismo.</summary>
    public string DerivarARevision()
    {
        if (Resultado != ResultadoPrecalificacion.ARevisar)
        {
            throw new InvalidOperationException("Solo un resultado A_REVISAR abre un caso.");
        }

        return NumeroCasoRevision = "REV-" + Convert.ToHexString(Huella("caso"))[..10];
    }

    /// <summary>
    /// Identificador de un evento: igual al repetir la misma decisión, así el outbox no lo admite dos veces.
    /// </summary>
    public Guid Identificador(string uso) => new(Huella(uso).AsSpan(0, 16));

    private static string Dinero(decimal valor) => valor.ToString("N2", FormatoDinero) + " USD";

    private byte[] Huella(string uso) =>
        SHA256.HashData(
            Encoding.UTF8.GetBytes(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{IdSolicitud:N}|{IdSimulacion:N}|{VersionReglas}|{Resultado}|{CapacidadPago:F2}|{uso}"
                )
            )
        );
}
