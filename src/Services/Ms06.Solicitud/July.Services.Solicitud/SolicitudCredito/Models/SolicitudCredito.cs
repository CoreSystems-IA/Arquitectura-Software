using System.Globalization;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Precalificacion;
using July.Services.Solicitudes.ValueObjects;

namespace July.Services.Solicitudes.Models;

/// <summary>La identidad la guarda MS-04: aquí solo se lee.</summary>
public sealed record IdentidadProspecto(string? Nombres, string? Cedula, string? Correo, string? Telefono)
{
    public static readonly IdentidadProspecto Ninguna = new(null, null, null, null);
}

/// <summary>Una fila de <c>solicitud_factor</c>.</summary>
public sealed class SolicitudFactor(int orden, string descripcion)
{
    public int Orden { get; private set; } = orden;

    public string Descripcion { get; private set; } = descripcion;
}

/// <summary>Una fila de <c>solicitud_documento</c>: el nombre del documento, no su contenido.</summary>
public sealed class SolicitudDocumento(string documento, DateTimeOffset recibidoEn, Guid registradoPor)
{
    public string Documento { get; private set; } = documento;

    public DateTimeOffset RecibidoEn { get; private set; } = recibidoEn;

    public Guid RegistradoPor { get; private set; } = registradoPor;
}

/// <summary>CLS-01 <c>SolicitudCredito</c>, con lo que necesitan los flujos 2 y 3 de CU-08.</summary>
public sealed class SolicitudCredito
{
    public const int LargoLinea = 20;
    public const int LargoDestino = 300;
    public const int LargoActividad = 150;
    public const int LargoFactor = 300;
    public const int LargoVersionReglas = 20;
    public const int LargoCaso = 20;
    public const int LargoDocumento = 150;
    private const int LargoMinimo = 3;

    private static readonly NumberFormatInfo FormatoDinero = new()
    {
        NumberGroupSeparator = ".",
        NumberDecimalSeparator = ",",
    };

    private readonly List<SolicitudDocumento> _documentos = [];
    private List<SolicitudFactor> _factores = [];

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

    public DateTimeOffset? SimulacionElegidaEn { get; private set; }

    public ResultadoPrecalificacion? Resultado { get; private set; }

    public decimal? CapacidadPago { get; private set; }

    public bool ResultadoCondicionado { get; private set; }

    public Guid? IdReglaPrecalificacion { get; private set; }

    public string? VersionReglas { get; private set; }

    public DateTimeOffset? PrecalificadoEn { get; private set; }

    public string? NumeroCasoRevision { get; private set; }

    // Vacía es siempre la misma instancia: el DTO se sigue comparando por valor.
    public IReadOnlyList<string> Factores =>
        _factores.Count == 0 ? [] : [.. _factores.OrderBy(f => f.Orden).Select(f => f.Descripcion)];

    public DateTimeOffset CreadaEn { get; private set; }

    /// <summary><c>documentosRecibidos</c>, en el orden en que llegaron.</summary>
    public IReadOnlyList<string> Documentos =>
        [
            .. _documentos
                .OrderBy(d => d.RecibidoEn)
                .ThenBy(d => d.Documento, StringComparer.Ordinal)
                .Select(d => d.Documento),
        ];

    public bool Recibido(string documento) => _documentos.Exists(d => d.Documento == documento);

    /// <summary>CLS-01 <c>registrarDocumento</c> (paso 41). <c>false</c> si ya estaba.</summary>
    public bool RegistrarDocumento(string documento, Guid colaborador, DateTimeOffset ahora)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documento);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(documento.Length, LargoDocumento, nameof(documento));
        if (Recibido(documento))
        {
            return false;
        }

        if (Estado != EstadoSolicitud.Confirmada)
        {
            throw new InvalidOperationException("La solicitud no admite documentos.");
        }

        _documentos.Add(new(documento, ahora, colaborador));
        return true;
    }

    /// <summary>Al Comité solo llega lo que se precalificó como APTO o A_REVISAR.</summary>
    public bool AdmiteResolucion => Resultado is ResultadoPrecalificacion.Apto or ResultadoPrecalificacion.ARevisar;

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

    /// <summary>
    /// CLS-01 <c>actualizarEstado</c>, solo hacia adelante: CONFIRMADA (paso 32), EN_RESOLUCION (43) y APROBADA o
    /// NEGADA (47).
    /// </summary>
    public void ActualizarEstado(EstadoSolicitud estado)
    {
        var anterior = estado switch
        {
            EstadoSolicitud.Confirmada => EstadoSolicitud.EnCaptura,
            EstadoSolicitud.EnResolucion => EstadoSolicitud.Confirmada,
            EstadoSolicitud.Aprobada or EstadoSolicitud.Negada => EstadoSolicitud.EnResolucion,
            _ => throw new InvalidOperationException("No se vuelve a la captura."),
        };
        if (Estado != anterior)
        {
            throw new InvalidOperationException("La solicitud no admite ese cambio de estado.");
        }

        if (estado == EstadoSolicitud.EnResolucion && !AdmiteResolucion)
        {
            throw new InvalidOperationException("La solicitud no está precalificada.");
        }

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

    /// <summary>Desde que está en el Comité, línea y precalificación ya no cambian.</summary>
    public bool Editable => Estado is EstadoSolicitud.EnCaptura or EstadoSolicitud.Confirmada;

    /// <summary>A9: en captura se vuelve a pedir lo que no cabe; confirmada, se conserva.</summary>
    public void CambiarLinea(string linea, bool montoVale, bool plazoVale)
    {
        if (!Editable)
        {
            throw new InvalidOperationException("La solicitud ya está en resolución.");
        }

        // La elegida se calculó con la línea anterior, y el resultado con ella.
        if (linea != LineaCodigo)
        {
            (IdSimulacionElegida, SimulacionElegidaEn) = (null, null);
            BorrarPrecalificacion();
        }

        LineaCodigo = linea;
        if (Estado == EstadoSolicitud.EnCaptura)
        {
            Monto = montoVale ? Monto : null;
            Plazo = plazoVale ? Plazo : null;
        }
    }

    /// <summary>CLS-01 <c>Simulacion.elegir</c>, guardado aquí (SAD-06): paso 50, ya confirmada.</summary>
    public void Elegir(Guid idSimulacion, DateTimeOffset ahora)
    {
        if (Estado != EstadoSolicitud.Confirmada)
        {
            throw new InvalidOperationException("La solicitud no está confirmada.");
        }

        if (IdSimulacionElegida != idSimulacion)
        {
            (IdSimulacionElegida, SimulacionElegidaEn) = (idSimulacion, ahora);
            BorrarPrecalificacion();
        }
    }

    /// <summary>
    /// Guarda lo que decidió MS-09 (SAD-06). <c>false</c>, sin cambiar nada, si no es de la simulación elegida, no
    /// es posterior a lo guardado o la solicitud ya está en resolución.
    /// </summary>
    public bool RegistrarPrecalificacion(PrecalificacionEmitida emitida)
    {
        ArgumentNullException.ThrowIfNull(emitida);
        if (
            !Editable
            || emitida is not { IdSimulacion: { } simulacion, IdRegla: { } regla, CapacidadPago: { } capacidad }
            || simulacion != IdSimulacionElegida
            || emitida.OcurridoEn <= PrecalificadoEn
        )
        {
            return false;
        }

        (Resultado, CapacidadPago, IdReglaPrecalificacion) = (emitida.Resultado, capacidad, regla);
        (VersionReglas, PrecalificadoEn) = (emitida.VersionReglas, emitida.OcurridoEn);
        ResultadoCondicionado = emitida.ResultadoCondicionado ?? false;
        NumeroCasoRevision = emitida.NumeroCasoRevision;
        _factores = [.. (emitida.Factores ?? []).Select((f, i) => new SolicitudFactor(i + 1, f))];
        return true;
    }

    private static string Dinero(decimal valor) => valor.ToString("N2", FormatoDinero) + " USD";

    private void BorrarPrecalificacion()
    {
        (Resultado, CapacidadPago, IdReglaPrecalificacion, VersionReglas) = (null, null, null, null);
        (ResultadoCondicionado, PrecalificadoEn, NumeroCasoRevision) = (false, null, null);
        _factores = [];
    }

    private void ExigirEnCaptura()
    {
        if (Estado != EstadoSolicitud.EnCaptura)
        {
            throw new InvalidOperationException("La solicitud ya está confirmada.");
        }
    }
}
