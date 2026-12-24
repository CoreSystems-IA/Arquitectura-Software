using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Features;

internal static class Errores
{
    public static readonly Error NoEncontrada = Error.NoEncontrado(
        "MS06.SOLICITUD_NO_ENCONTRADA",
        "La solicitud no existe."
    );

    public static readonly Error LineaNoVigente = Error.Conflicto(
        "MS06.LINEA_NO_VIGENTE",
        "La línea de crédito no está vigente."
    );

    public static readonly Error Confirmada = Error.Conflicto(
        "MS06.SOLICITUD_CONFIRMADA",
        "La solicitud ya está confirmada."
    );

    public static readonly Error Cambio = Error.Conflicto(
        "MS06.SOLICITUD_CAMBIO",
        "La solicitud cambió mientras se guardaba; vuelva a intentarlo."
    );

    public static readonly Error SinConfirmar = Error.Conflicto(
        "MS06.SOLICITUD_SIN_CONFIRMAR",
        "Primero hay que confirmar la solicitud."
    );

    public static readonly Error SimulacionAjena = Error.Conflicto(
        "MS06.SIMULACION_NO_VALIDA",
        "La simulación no es de esta solicitud y su línea actual."
    );

    public static Error Incompleta(CampoSolicitud campo) =>
        Error.Conflicto("MS06.CAPTURA_INCOMPLETA", $"Falta el dato {ValorCls.De(campo)}.");
}

internal static class Captura
{
    /// <summary>Cuántas veces se relee si otra escritura se adelantó.</summary>
    public const int Intentos = 3;

    /// <summary>A MS-04 solo se le pregunta cuando ya no falta nada del crédito.</summary>
    public static async Task<(CampoSolicitud? Campo, IdentidadProspecto Identidad)> PendienteAsync(
        this IProspectos prospectos,
        SolicitudCredito solicitud,
        CancellationToken cancelacion
    )
    {
        var identidad =
            solicitud.Monto is null || solicitud.Plazo is null || solicitud.Destino is null
                ? IdentidadProspecto.Ninguna
                : await prospectos.IdentidadAsync(solicitud.IdProspecto, cancelacion).ConfigureAwait(false);
        return (solicitud.CampoPendiente(identidad), identidad);
    }
}
