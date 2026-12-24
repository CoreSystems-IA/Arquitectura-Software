using System.Globalization;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Logging;
using Turno = July.Services.Conversaciones.Features.AtenderMensaje.V1.AtenderMensajeManejador.Turno;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>CU-08 flujo 2, pasos 63 a 86 (A10 a A14): precalificación, documentos y cita.</summary>
public sealed partial class FlujoDosCierre(
    ISolicitudes solicitudes,
    ISimulaciones simulaciones,
    IPrecalificaciones precalificaciones,
    IAgenda agenda,
    IProspectos prospectos,
    FlujoDosSimulacion simulacion,
    TimeProvider reloj,
    ILogger<FlujoDosCierre> registro
)
{
    private const string VerDocumentos = "Ver documentos";
    private const string Agendar = "Agendar una cita";
    private const string ElegirAlternativa = "Elegir esta alternativa";
    private const string SimularOtraVez = "Simular otra vez";
    private const string OtraAgencia = "Otra agencia";
    private const string Separador = " · ";

    private static readonly string[] TrasResultado = [VerDocumentos, Agendar];
    private static readonly string[] FormatosFecha = ["dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss.FFFFFFF"];
    private static readonly TimeZoneInfo Ecuador = TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil");

    internal static bool Atiende(string paso) =>
        paso
            is Pasos.Resultado
                or Pasos.NoApto
                or Pasos.Documentos
                or Pasos.Agencias
                or Pasos.Horarios
                or Pasos.CitaReservada;

    internal async Task AtenderAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        bool Eligio(string opcion) => AtenderMensajeManejador.Es(turno.Eleccion, opcion);
        switch (turno.Conversacion.UltimoPaso)
        {
            case Pasos.Resultado or Pasos.Documentos when Eligio(VerDocumentos):
                await MostrarDocumentosAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Resultado or Pasos.Documentos when Eligio(Agendar):
                await OfrecerAgenciasAsync(july, turno, null, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.NoApto when Eligio(ElegirAlternativa):
                await ElegirAlternativaAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.NoApto when Eligio(SimularOtraVez):
                await FlujoDosSimulacion.PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Agencias:
                await ElegirAgenciaAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Horarios when Eligio(OtraAgencia):
                await OfrecerAgenciasAsync(july, turno, null, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Horarios:
                await ReservarAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            default:
                await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
        }
    }

    internal async Task RepetirAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        switch (c.UltimoPaso)
        {
            case Pasos.Resultado:
                await july.DecirAsync(turno, "¿Qué quieres hacer ahora?", TrasResultado, cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.Documentos:
                await july.DecirAsync(turno, "¿Agendamos tu cita?", [Agendar], cancelacion).ConfigureAwait(false);
                break;
            case Pasos.NoApto:
                // La ya elegida no se vuelve a ofrecer (NO_APTO por edad después de elegirla).
                var sugerida = await AlternativaPendienteAsync(c, cancelacion).ConfigureAwait(false);
                var hay =
                    sugerida is not null
                    && sugerida.IdSimulacion
                        != (await simulacion.SolicitudAsync(c, cancelacion).ConfigureAwait(false)).IdSimulacionElegida;
                await july.DecirAsync(turno, "¿Qué quieres hacer ahora?", TrasNoApto(hay), cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.Agencias:
                await OfrecerAgenciasAsync(july, turno, null, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Horarios:
                var agencias = await agenda.AgenciasAsync(cancelacion).ConfigureAwait(false);
                await OfrecerHorariosAsync(july, turno, agencias, cancelacion).ConfigureAwait(false);
                break;
            default:
                var solicitud = await simulacion.SolicitudAsync(c, cancelacion).ConfigureAwait(false);
                if (!await RecordarCitaAsync(july, turno, solicitud.IdLead, cancelacion).ConfigureAwait(false))
                {
                    await OfrecerCitaAsync(july, turno, "No encuentro tu cita.", cancelacion).ConfigureAwait(false);
                }

                break;
        }
    }

    /// <summary>Paso 86 en adelante. <c>false</c> si el lead nunca tuvo cita.</summary>
    internal async Task<bool> RecordarCitaAsync(
        AtenderMensajeManejador july,
        Turno turno,
        Guid idLead,
        CancellationToken cancelacion
    )
    {
        var citas = await agenda.CitasAsync(idLead, cancelacion).ConfigureAwait(false);
        if (citas.Count == 0)
        {
            return false;
        }

        if (citas.LastOrDefault(x => x.FechaHora > reloj.GetUtcNow()) is not { } cita)
        {
            await OfrecerCitaAsync(
                    july,
                    turno,
                    $"Tu cita del {Fecha(citas[^1].FechaHora)} (hora de Ecuador) ya pasó.",
                    cancelacion
                )
                .ConfigureAwait(false);
            return true;
        }

        var agencias = await agenda.AgenciasAsync(cancelacion).ConfigureAwait(false);
        turno.Conversacion.GuardarAvance(Pasos.CitaReservada);
        await july.DecirAsync(
                turno,
                $"Tu cita: {Fecha(cita.FechaHora)} (hora de Ecuador), agencia {Nombre(agencias, cita.Agencia)}.",
                [FlujoDosSimulacion.PedirAsesor],
                cancelacion
            )
            .ConfigureAwait(false);
        return true;
    }

    /// <summary>Pasos 63 a 72 y A10 a A12.</summary>
    internal async Task PrecalificarAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var solicitud = await simulacion.SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        if (solicitud.IdSimulacionElegida is not { } elegida)
        {
            await PedirSimularAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        try
        {
            await prospectos.ConsultarSocioAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // A10: el resultado sale condicionado.
            SinConsultaSocio(registro, ex.GetType().Name);
        }

        var contestacion = await precalificaciones
            .PrecalificarAsync(FlujoDos.IdSolicitud(c), cancelacion)
            .ConfigureAwait(false);
        if (contestacion.Rechazo is { } rechazo)
        {
            if (rechazo.Codigo is "MS09.SIN_SIMULACION" or "MS09.SIMULACION_NO_VALIDA")
            {
                await PedirSimularAsync(july, turno, cancelacion).ConfigureAwait(false);
                return;
            }

            await july.DecirAsync(
                    turno,
                    $"Ahora no puedo precalificar tu solicitud. {rechazo.Texto} Un asesor puede orientarte.",
                    [FlujoDosSimulacion.Precalificar, FlujoDosSimulacion.VerRequisitos, FlujoDosSimulacion.PedirAsesor],
                    cancelacion
                )
                .ConfigureAwait(false);
            return;
        }

        var p = contestacion.Valor!;
        if (p.Resultado != ResultadoPrecalificacion.NoApto)
        {
            var caso = p.NumeroCasoRevision is null
                ? string.Empty
                : $"\nTu caso necesita una revisión del Comité de crédito. Número de caso: {p.NumeroCasoRevision}.";
            var etiqueta = p.Resultado == ResultadoPrecalificacion.Apto ? "apto" : "a revisar";
            c.GuardarAvance(Pasos.Resultado);
            await july.DecirAsync(
                    turno,
                    $"Resultado preliminar y no vinculante: {etiqueta}.\n{p.Explicacion}{caso}",
                    TrasResultado,
                    cancelacion
                )
                .ConfigureAwait(false);
            return;
        }

        var todas = await simulaciones.ListarAsync(FlujoDos.IdSolicitud(c), cancelacion).ConfigureAwait(false);
        SimulacionRespuesta? alternativa = null;

        // Si la cuota ya cabía, el motivo es la edad: ningún otro monto o plazo lo cambia.
        if (todas.FirstOrDefault(s => s.IdSimulacion == elegida)?.CuotaMensual > p.CapacidadPago)
        {
            alternativa = await simulaciones
                .AlternativaAsync(
                    elegida,
                    AtenderMensajeManejador.IdDeterminista($"alternativa:{turno.IdMensaje}"),
                    p.CapacidadPago,
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        var opcion = alternativa is null
            ? string.Empty
            : $"\nSí cabe: {FlujoDosSimulacion.Dinero(alternativa.Monto)} a {alternativa.Plazo} meses, con una cuota de {FlujoDosSimulacion.Dinero(alternativa.CuotaMensual)}.";
        c.GuardarAvance(Pasos.NoApto);
        await july.DecirAsync(
                turno,
                $"Resultado preliminar y no vinculante: por ahora no es apto.\n{p.Explicacion}{opcion}",
                TrasNoApto(alternativa is not null),
                cancelacion
            )
            .ConfigureAwait(false);
    }

    /// <summary>Sin cita por delante se espera en 2·76, que ya sabe agendar.</summary>
    private static Task OfrecerCitaAsync(
        AtenderMensajeManejador july,
        Turno turno,
        string motivo,
        CancellationToken cancelacion
    )
    {
        turno.Conversacion.GuardarAvance(Pasos.Documentos);
        return july.DecirAsync(turno, motivo, [Agendar, FlujoDosSimulacion.PedirAsesor], cancelacion);
    }

    private static string[] TrasNoApto(bool conAlternativa) =>
        conAlternativa
            ? [ElegirAlternativa, SimularOtraVez, FlujoDosSimulacion.PedirAsesor]
            : [SimularOtraVez, FlujoDosSimulacion.PedirAsesor];

    private static string Recortar(string opcion) =>
        opcion.Length <= Mensaje.LargoOpcion ? opcion : opcion[..Mensaje.LargoOpcion];

    /// <summary>Hora de Ecuador; los segundos solo si los hay, para que dos horarios no se lean igual.</summary>
    private static string Fecha(DateTimeOffset fecha)
    {
        var local = TimeZoneInfo.ConvertTime(fecha, Ecuador);
        return local.ToString(
            local.Ticks % TimeSpan.TicksPerMinute == 0 ? FormatosFecha[0] : FormatosFecha[1],
            CultureInfo.InvariantCulture
        );
    }

    private static string Nombre(IReadOnlyList<AgenciaRespuesta> agencias, string codigo) =>
        agencias.FirstOrDefault(a => a.Codigo == codigo)?.Nombre ?? codigo;

    /// <summary>Dos agencias con el mismo nombre se distinguen por el código.</summary>
    private static string Etiqueta(IReadOnlyList<AgenciaRespuesta> agencias, AgenciaRespuesta agencia) =>
        Recortar(
            agencias.Count(a => AtenderMensajeManejador.Es(a.Nombre, agencia.Nombre)) == 1
                ? agencia.Nombre
                : $"{agencia.Codigo}{Separador}{agencia.Nombre}"
        );

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo consultar la condición de socio ({Tipo}).")]
    private static partial void SinConsultaSocio(ILogger registro, string tipo);

    private static Task PedirSimularAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        turno.Conversacion.GuardarAvance(Pasos.LineaCambiada);
        return july.DecirAsync(
            turno,
            "Antes de precalificar, simulemos con tu línea actual.",
            [FlujoDosSimulacion.SimularConLinea],
            cancelacion
        );
    }

    /// <summary>Pasos 73 a 76 y A13.</summary>
    private async Task MostrarDocumentosAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var solicitud = await simulacion.SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        var texto = await simulacion.RequisitosAsync(c, solicitud, cancelacion).ConfigureAwait(false)
            ?? "Tu línea ya no está publicada; un asesor puede indicarte los documentos.";
        c.GuardarAvance(Pasos.Documentos);
        await july.DecirAsync(turno, texto, [Agendar], cancelacion).ConfigureAwait(false);
    }

    /// <summary>La alternativa de MS-07 que aún no se eligió: la última simulación, si es SUGERIDA.</summary>
    private async Task<SimulacionRespuesta?> AlternativaPendienteAsync(Conversacion c, CancellationToken cancelacion)
    {
        var solicitud = await simulacion.SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        var todas = await simulaciones.ListarAsync(FlujoDos.IdSolicitud(c), cancelacion).ConfigureAwait(false);
        return todas is [.., { Origen: "SUGERIDA" } ultima] && ultima.Linea == solicitud.Linea ? ultima : null;
    }

    private async Task ElegirAlternativaAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        if (await AlternativaPendienteAsync(c, cancelacion).ConfigureAwait(false) is not { } alternativa)
        {
            await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        await solicitudes
            .ElegirAsync(FlujoDos.IdSolicitud(c), alternativa.IdSimulacion, cancelacion)
            .ConfigureAwait(false);
        await FlujoDosSimulacion.InformarElegidaAsync(july, turno, alternativa, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Paso 77. <paramref name="sinEsta"/> es la que no tiene horarios.</summary>
    private async Task OfrecerAgenciasAsync(
        AtenderMensajeManejador july,
        Turno turno,
        string? sinEsta,
        CancellationToken cancelacion
    )
    {
        var agencias = await agenda.AgenciasAsync(cancelacion).ConfigureAwait(false);
        string[] opciones = [.. agencias.Where(a => a.Codigo != sinEsta).Take(10).Select(a => Etiqueta(agencias, a))];
        turno.Conversacion.GuardarAvance(Pasos.Agencias);
        await july.DecirAsync(
                turno,
                opciones.Length == 0
                    ? "Ahora no hay otra agencia disponible. Un asesor puede coordinar tu cita."
                    : "¿En qué agencia prefieres que te atendamos?",
                opciones.Length == 0 ? [FlujoDosSimulacion.PedirAsesor] : opciones,
                cancelacion
            )
            .ConfigureAwait(false);
    }

    private async Task ElegirAgenciaAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var agencias = await agenda.AgenciasAsync(cancelacion).ConfigureAwait(false);
        var agencia = agencias.FirstOrDefault(a => AtenderMensajeManejador.Es(turno.Eleccion, Etiqueta(agencias, a)));
        if (agencia is null)
        {
            await OfrecerAgenciasAsync(july, turno, null, cancelacion).ConfigureAwait(false);
            return;
        }

        turno.Conversacion.ProponerAgencia(agencia.Codigo);
        await OfrecerHorariosAsync(july, turno, agencias, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 78 a 80 y A14: sin «hasta», MS-10 da los más cercanos.</summary>
    private async Task OfrecerHorariosAsync(
        AtenderMensajeManejador july,
        Turno turno,
        IReadOnlyList<AgenciaRespuesta> agencias,
        CancellationToken cancelacion
    )
    {
        var codigo = turno.Conversacion.AgenciaPropuesta!;
        var nombre = Nombre(agencias, codigo);
        var libres = await agenda.HorariosAsync(codigo, reloj.GetUtcNow(), cancelacion).ConfigureAwait(false);
        if (libres is null or [])
        {
            await july.DecirAsync(turno, $"No hay horarios libres en {nombre}.", null, cancelacion)
                .ConfigureAwait(false);
            await OfrecerAgenciasAsync(july, turno, codigo, cancelacion).ConfigureAwait(false);
            return;
        }

        turno.Conversacion.GuardarAvance(Pasos.Horarios);
        // La agencia va en la opción: un horario pulsado tarde, de otra agencia, no se reserva aquí.
        await july.DecirAsync(
                turno,
                $"Estos son los horarios libres en {nombre} (hora de Ecuador):",
                [.. libres.Take(9).Select(h => Recortar($"{Fecha(h)}{Separador}{nombre}")), OtraAgencia],
                cancelacion
            )
            .ConfigureAwait(false);
    }

    /// <summary>Pasos 81 a 86.</summary>
    private async Task ReservarAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var agencias = await agenda.AgenciasAsync(cancelacion).ConfigureAwait(false);
        var codigo = c.AgenciaPropuesta!;
        var nombre = Nombre(agencias, codigo);
        var texto = turno.Eleccion.Split(Separador)[0].Trim();

        // El horario sale del texto y no de la lista libre: en un reintento ya no está libre.
        if (
            !DateTime.TryParseExact(
                texto,
                FormatosFecha,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var local
            )
            || !(
                AtenderMensajeManejador.Es(turno.Eleccion, texto)
                // Las opciones se recortan a 120.
                || AtenderMensajeManejador.Es(turno.Eleccion, Recortar($"{texto}{Separador}{nombre}"))
            )
        )
        {
            await OfrecerHorariosAsync(july, turno, agencias, cancelacion).ConfigureAwait(false);
            return;
        }

        var solicitud = await simulacion.SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        var contestacion = await agenda
            .ReservarAsync(
                AtenderMensajeManejador.IdDeterminista($"cita:{turno.IdMensaje}"),
                solicitud.IdLead,
                codigo,
                new DateTimeOffset(local, Ecuador.GetUtcOffset(local)),
                cancelacion
            )
            .ConfigureAwait(false);
        switch (contestacion.Rechazo?.Codigo)
        {
            case null:
                c.GuardarAvance(Pasos.CitaReservada);
                await july.DecirAsync(
                        turno,
                        $"Tu cita quedó reservada: {Fecha(contestacion.Valor!.FechaHora)} (hora de Ecuador), agencia {nombre}.",
                        null,
                        cancelacion
                    )
                    .ConfigureAwait(false);
                break;
            case "MS10.AGENCIA_NO_ENCONTRADA":
                await july.DecirAsync(turno, contestacion.Rechazo.Texto, null, cancelacion).ConfigureAwait(false);
                await OfrecerAgenciasAsync(july, turno, codigo, cancelacion).ConfigureAwait(false);
                break;
            case "MS10.HORARIO_OCUPADO" or "MS10.HORARIO_PASADO" or "MS10.HORARIO_NO_PUBLICADO":
                await july.DecirAsync(turno, contestacion.Rechazo.Texto, null, cancelacion).ConfigureAwait(false);
                await OfrecerHorariosAsync(july, turno, agencias, cancelacion).ConfigureAwait(false);
                break;
            default:
                throw new InvalidOperationException($"MS-10 no reservó: {contestacion.Rechazo.Codigo}.");
        }
    }
}
