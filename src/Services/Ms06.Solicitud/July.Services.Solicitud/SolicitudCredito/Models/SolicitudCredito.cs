using System.Globalization;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.ValueObjects;

namespace July.Services.Solicitudes.Models;

/// <summary>La identidad la guarda MS-04: aquí solo se lee.</summary>
public sealed record IdentidadProspecto(string? Nombres, string? Cedula, string? Correo, string? Telefono)
{
    public static readonly IdentidadProspecto Ninguna = new(null, null, null, null);
}

/// <summary>CLS-01 <c>SolicitudCredito</c>, con lo que necesita la captura (CU-08 flujo 2).</summary>
public sealed class SolicitudCredito
{
    public const int LargoLinea = 20;
    public const int LargoDestino = 300;
    public const int LargoActividad = 150;
    private const int LargoMinimo = 3;

    private static readonly NumberFormatInfo FormatoDinero = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
    };

    private SolicitudCredito() { }

    public Guid IdSolicitud { get; private set; }

    public Guid IdLead { get; private set; }

    public Guid IdProspecto { get; private set; }

    public string LineaCodigo { get; private set; } = string.Empty;

    public decimal? Monto { get; private set; }

    public int? Plazo { get; private set; }

    public string? Destino { get; private set; }

    public decimal? IngresosMensuales { get; private set; }

    public OrigenDato? IngresosOrigen { get; private set; }

    public string? ActividadEconomica { get; private set; }

    public OrigenDato? ActividadOrigen { get; private set; }

    public EstadoSolicitud Estado { get; private set; }

    public Guid? IdSimulacionElegida { get; private set; }

    public DateTimeOffset CreadaEn { get; private set; }

    public static SolicitudCredito Iniciar(
        Guid idSolicitud,
        Guid idLead,
        Guid idProspecto,
        string linea,
        DateTimeOffset ahora
    ) =>
        new()
        {
            IdSolicitud = idSolicitud,
            IdLead = idLead,
            IdProspecto = idProspecto,
            LineaCodigo = linea,
            Estado = EstadoSolicitud.EnCaptura,
            CreadaEn = ahora,
        };

    public CampoSolicitud? CampoPendiente(IdentidadProspecto identidad)
    {
        ArgumentNullException.ThrowIfNull(identidad);
        (CampoSolicitud Campo, bool Falta)[] orden =
        [
            (CampoSolicitud.Monto, Monto is null),
            (CampoSolicitud.Plazo, Plazo is null),
            (CampoSolicitud.Destino, Destino is null),
            (CampoSolicitud.Nombres, string.IsNullOrEmpty(identidad.Nombres)),
            (CampoSolicitud.Cedula, string.IsNullOrEmpty(identidad.Cedula)),
            (CampoSolicitud.Correo, string.IsNullOrEmpty(identidad.Correo)),
            (CampoSolicitud.Telefono, string.IsNullOrEmpty(identidad.Telefono)),
            (CampoSolicitud.IngresosMensuales, IngresosMensuales is null),
            (CampoSolicitud.ActividadEconomica, ActividadEconomica is null),
        ];
        return orden.Where(o => o.Falta).Select(o => (CampoSolicitud?)o.Campo).FirstOrDefault();
    }

    /// <summary>
    /// Devuelve el motivo y conserva lo anterior, o guarda el dato. <paramref name="validarCondiciones"/> es la
    /// regla de la línea (MS-08): se llama con el monto o con el plazo, nunca con los dos.
    /// </summary>
    public async Task<string?> RegistrarDatoAsync(
        CampoSolicitud campo,
        string valor,
        Func<decimal?, int?, Task<string?>> validarCondiciones
    )
    {
        ArgumentNullException.ThrowIfNull(valor);
        ArgumentNullException.ThrowIfNull(validarCondiciones);
        ExigirEnCaptura();
        var texto = valor.Trim();
        switch (campo)
        {
            case CampoSolicitud.Monto:
            {
                if (LecturaValores.Dinero(texto) is not { } monto)
                {
                    return "Necesito el monto en números, por ejemplo 5000.";
                }

                var motivo = await validarCondiciones(monto, null).ConfigureAwait(false);
                Monto = motivo is null ? monto : Monto;
                return motivo;
            }

            case CampoSolicitud.Plazo:
            {
                // 0 no es un plazo de ninguna línea: así el motivo de lo ilegible también es el de MS-08.
                var plazo = LecturaValores.Plazo(texto) ?? 0;
                var motivo = await validarCondiciones(null, plazo).ConfigureAwait(false);
                if (motivo is not null || plazo == 0)
                {
                    return motivo ?? "Dime el plazo en meses, por ejemplo 24.";
                }

                Plazo = plazo;
                return null;
            }

            case CampoSolicitud.Destino:
                if (texto.Length is < LargoMinimo or > LargoDestino)
                {
                    return "Cuéntame en pocas palabras para qué usarás el crédito.";
                }

                Destino = texto;
                return null;

            case CampoSolicitud.IngresosMensuales:
                if (LecturaValores.Dinero(texto) is not { } ingresos)
                {
                    return "Necesito tus ingresos mensuales en números, por ejemplo 1400.";
                }

                (IngresosMensuales, IngresosOrigen) = (ingresos, OrigenDato.Declarado);
                return null;

            case CampoSolicitud.ActividadEconomica:
                if (texto.Length is < LargoMinimo or > LargoActividad)
                {
                    return "Cuéntame a qué te dedicas, por ejemplo «tienda de abarrotes».";
                }

                (ActividadEconomica, ActividadOrigen) = (texto, OrigenDato.Declarado);
                return null;

            default:
                throw new ArgumentOutOfRangeException(nameof(campo), campo, "La identidad se registra en MS-04.");
        }
    }

    /// <summary>El texto que el prospecto confirma; exige la captura completa.</summary>
    public string Resumir(string nombreLinea, IdentidadProspecto identidad)
    {
        ArgumentNullException.ThrowIfNull(identidad);
        if (CampoPendiente(identidad) is not null)
        {
            throw new InvalidOperationException("La captura está incompleta.");
        }

        return string.Join(
            '\n',
            $"Línea: {nombreLinea}",
            $"Monto: {Dinero(Monto!.Value)}",
            $"Plazo: {Plazo} meses",
            $"Destino: {Destino}",
            $"Nombres: {identidad.Nombres}",
            $"Cédula: {identidad.Cedula}",
            $"Correo: {identidad.Correo}",
            $"Teléfono: {identidad.Telefono}",
            $"Ingresos mensuales: {Dinero(IngresosMensuales!.Value)}",
            $"Actividad: {ActividadEconomica}"
        );
    }

    /// <summary>En esta historia solo confirma; la resolución del Comité es del flujo 3.</summary>
    public void ActualizarEstado(EstadoSolicitud estado)
    {
        if (estado != EstadoSolicitud.Confirmada)
        {
            throw new InvalidOperationException("Solo se puede confirmar.");
        }

        ExigirEnCaptura();
        if (
            Monto is null
            || Plazo is null
            || Destino is null
            || IngresosMensuales is null
            || ActividadEconomica is null
        )
        {
            throw new InvalidOperationException("La captura está incompleta.");
        }

        Estado = estado;
    }

    /// <summary>A9: en captura se vuelve a pedir lo que no cabe; confirmada, se conserva.</summary>
    public void CambiarLinea(string linea, bool montoVale, bool plazoVale)
    {
        // La elegida se calculó con la línea anterior.
        IdSimulacionElegida = linea == LineaCodigo ? IdSimulacionElegida : null;
        LineaCodigo = linea;
        if (Estado == EstadoSolicitud.EnCaptura)
        {
            Monto = montoVale ? Monto : null;
            Plazo = plazoVale ? Plazo : null;
        }
    }

    /// <summary>CLS-01 <c>Simulacion.elegir</c>, guardado aquí (SAD-06): paso 50, ya confirmada.</summary>
    public void Elegir(Guid idSimulacion)
    {
        if (Estado != EstadoSolicitud.Confirmada)
        {
            throw new InvalidOperationException("La solicitud no está confirmada.");
        }

        IdSimulacionElegida = idSimulacion;
    }

    private static string Dinero(decimal valor) => valor.ToString("N2", FormatoDinero) + " USD";

    private void ExigirEnCaptura()
    {
        if (Estado != EstadoSolicitud.EnCaptura)
        {
            throw new InvalidOperationException("La solicitud ya está confirmada.");
        }
    }
}
