using July.BuildingBlocks.Core.Results;

namespace July.Services.Precalificaciones.Features;

internal static class Guardado
{
    /// <summary>Cuántas veces se relee si otra escritura se adelantó.</summary>
    public const int Intentos = 3;
}

internal static class Errores
{
    public static readonly Error SolicitudNoEncontrada = Error.NoEncontrado(
        "MS09.SOLICITUD_NO_ENCONTRADA",
        "La solicitud no existe."
    );

    public static readonly Error SinConfirmar = Error.Conflicto(
        "MS09.SOLICITUD_SIN_CONFIRMAR",
        "La solicitud no está confirmada."
    );

    public static readonly Error SinSimulacion = Error.Conflicto(
        "MS09.SIN_SIMULACION",
        "Falta elegir un escenario simulado."
    );

    public static readonly Error SimulacionAjena = Error.Conflicto(
        "MS09.SIMULACION_NO_VALIDA",
        "La simulación elegida no es de esta solicitud y su línea."
    );

    public static readonly Error SinProspecto = Error.Conflicto(
        "MS09.SIN_PROSPECTO",
        "El prospecto de la solicitud no existe."
    );

    public static readonly Error SinRegla = Error.Conflicto(
        "MS09.SIN_REGLA",
        "No hay reglas de precalificación vigentes."
    );

    public static readonly Error Cambio = Error.Conflicto(
        "MS09.PRECALIFICACION_CAMBIO",
        "La precalificación cambió mientras se publicaba; vuelva a intentarlo."
    );

    public static readonly Error ReglaExistente = Error.Conflicto(
        "MS09.REGLA_EXISTENTE",
        "Ese identificador ya está en uso."
    );

    public static readonly Error ReglaCambio = Error.Conflicto(
        "MS09.REGLA_CAMBIO",
        "La regla cambió mientras se publicaba; vuelva a intentarlo."
    );
}
