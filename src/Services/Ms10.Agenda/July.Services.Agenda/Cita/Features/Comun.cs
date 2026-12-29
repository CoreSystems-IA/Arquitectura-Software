using System.Globalization;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Agenda.Features;

internal static class Guardado
{
    /// <summary>Cuántas veces se relee si otra escritura se adelantó.</summary>
    public const int Intentos = 3;
}

internal static class Errores
{
    public static readonly Error AgenciaNoEncontrada = Error.NoEncontrado(
        "MS10.AGENCIA_NO_ENCONTRADA",
        "La agencia no existe o no está activa."
    );

    public static readonly Error CitaNoEncontrada = Error.NoEncontrado("MS10.CITA_NO_ENCONTRADA", "La cita no existe.");

    public static readonly Error CitaExistente = Error.Conflicto(
        "MS10.CITA_EXISTENTE",
        "Ese identificador ya está en uso."
    );

    public static readonly Error HorarioNoPublicado = Error.Conflicto(
        "MS10.HORARIO_NO_PUBLICADO",
        "La agencia no publicó ese horario."
    );

    public static readonly Error HorarioPasado = Error.Conflicto("MS10.HORARIO_PASADO", "Ese horario ya pasó.");

    public static readonly Error HorarioOcupado = Error.Conflicto(
        "MS10.HORARIO_OCUPADO",
        "Ese horario ya está reservado."
    );

    public static readonly Error NoEsSuAsesor = Error.Prohibido(
        "MS10.NO_ES_SU_LEAD",
        "Solo el asesor del lead programa su recordatorio."
    );

    public static readonly Error RecordatorioNoValido = Error.Conflicto(
        "MS10.RECORDATORIO_NO_VALIDO",
        "La fecha debe ser futura y anterior a la cita, que no puede estar confirmada ni atendida."
    );

    public static readonly Error CitaAtendida = Error.Conflicto("MS10.CITA_ATENDIDA", "La cita ya se atendió.");

    public static readonly Error AunNoEsLaHora = Error.Conflicto(
        "MS10.CITA_NO_ATENDIBLE",
        "La atención se registra desde la hora de la cita."
    );

    public static readonly Error OtraAgencia = Error.Prohibido(
        "MS10.OTRA_AGENCIA",
        "Solo puede trabajar con las citas de su agencia."
    );

    public static readonly Error SinAcceso = Error.Prohibido(
        "MS10.NO_ES_SU_LEAD",
        "Solo el asesor del lead ve sus citas."
    );

    public static readonly Error Cambio = Error.Conflicto(
        "MS10.CAMBIO",
        "La agenda cambió mientras se guardaba; vuelva a intentarlo."
    );
}

internal static class Horarios
{
    private static readonly TimeZoneInfo Ecuador = TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil");

    /// <summary>Por qué no se puede ocupar el horario (sin mirar si ya tiene cita); <c>null</c> si se puede.</summary>
    public static async Task<(Error? Error, Agencia? Agencia)> RevisarAsync(
        this IAgenciaRepositorio agencias,
        string codigo,
        DateTimeOffset fechaHora,
        DateTimeOffset ahora,
        CancellationToken cancelacion
    )
    {
        var agencia = await agencias.ObtenerAsync(codigo, cancelacion).ConfigureAwait(false);
        if (agencia is not { Activa: true })
        {
            return (Errores.AgenciaNoEncontrada, null);
        }

        if (fechaHora <= ahora)
        {
            return (Errores.HorarioPasado, agencia);
        }

        var publicados = await agencias
            .PublicadosAsync(codigo, fechaHora, fechaHora, cancelacion)
            .ConfigureAwait(false);
        return (publicados.Count == 0 ? Errores.HorarioNoPublicado : null, agencia);
    }

    /// <summary>Paso 84, sin datos personales del prospecto.</summary>
    public static Task AvisarAsync(
        this IEventPublisher publicador,
        string hecho,
        Agencia agencia,
        DateTimeOffset fechaHora,
        DateTimeOffset ahora,
        CancellationToken cancelacion
    )
    {
        var local = TimeZoneInfo.ConvertTime(fechaHora, Ecuador);
        return publicador.PublishAsync(
            new EnviarAviso
            {
                OcurridoEn = ahora,
                RolDestino = RolColaborador.Agencia,
                Agencia = agencia.Codigo,
                Contenido = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Cita {hecho} en la agencia {agencia.Nombre}: {local:dd/MM/yyyy} a las {local:HH:mm}."
                ),
            },
            cancelacion
        );
    }
}
