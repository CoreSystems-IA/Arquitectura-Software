using System.Globalization;
using System.Text;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using Turno = July.Services.Conversaciones.Features.AtenderMensaje.V1.AtenderMensajeManejador.Turno;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>
/// CU-08 flujo 2, pasos 37 a 62 (A6 a A9). Las simulaciones son de MS-07 y la elegida, de MS-06: no se copian.
/// </summary>
public sealed class FlujoDosSimulacion(
    ISolicitudes solicitudes,
    ISimulaciones simulaciones,
    ILeads leads,
    IProspectos prospectos,
    ICatalogoLineas catalogo
)
{
    internal const string Precalificar = "Precalificar";
    internal const string SimularConLinea = "Simular con esta línea";
    internal const string VerRequisitos = "Ver requisitos";
    internal const string PedirAsesor = "Hablar con un asesor";
    private const string VerCosto = "Ver el costo total";
    private const string Comparar = "Comparar otro monto o plazo";
    private const string Seguir = "Seguir con esta simulación";
    private const string OpcionA = "Opción A";
    private const string OpcionB = "Opción B";
    private const string VerLineas = "Ver líneas de crédito";
    private const int LargoTabla = 3500;

    private static readonly string[] TrasSimular = [VerCosto, Comparar, Seguir];
    private static readonly string[] TrasComparar = [OpcionA, OpcionB, Comparar];
    private static readonly string[] TrasElegir = [Precalificar, VerLineas, VerRequisitos];
    private static readonly string[] TrasCambiar = [SimularConLinea, VerRequisitos, VerLineas];

    internal static bool Atiende(string paso) =>
        paso
            is Pasos.Simulada
                or Pasos.OtroEscenario
                or Pasos.Comparacion
                or Pasos.Elegida
                or Pasos.Lineas
                or Pasos.LineaCambiada;

    internal static string Dinero(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture) + " USD";

    /// <summary>Paso 45.</summary>
    internal static Task PedirCondicionesAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        turno.Conversacion.GuardarAvance(Pasos.OtroEscenario);
        return july.DecirAsync(
            turno,
            "¿Qué monto y plazo quieres simular? Por ejemplo, «5000 a 24 meses».",
            [VerLineas, PedirAsesor],
            cancelacion
        );
    }

    /// <summary>Pasos 52 y 51.</summary>
    internal static Task InformarElegidaAsync(
        AtenderMensajeManejador july,
        Turno turno,
        SimulacionRespuesta? elegida,
        CancellationToken cancelacion
    )
    {
        turno.Conversacion.GuardarAvance(Pasos.Elegida);
        var texto = elegida is null
            ? "¿Qué hacemos ahora?"
            : $"Elegiste {Dinero(elegida.Monto)} a {elegida.Plazo} meses, con una cuota de {Dinero(elegida.CuotaMensual)}. ¿Qué hacemos ahora?";
        return july.DecirAsync(turno, texto, TrasElegir, cancelacion);
    }

    /// <summary>Devuelve <c>true</c> si, elegida la línea, falta iniciar la solicitud.</summary>
    internal async Task<bool> AtenderAsync(
        AtenderMensajeManejador july,
        Turno turno,
        IntencionRespuesta detectada,
        CancellationToken cancelacion
    )
    {
        bool Eligio(string opcion) => AtenderMensajeManejador.Es(turno.Eleccion, opcion);
        switch (turno.Conversacion.UltimoPaso)
        {
            case Pasos.Simulada when Eligio(VerCosto):
                await MostrarCostoAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Simulada or Pasos.Comparacion when Eligio(Comparar):
                await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Simulada when Eligio(Seguir):
                await ElegirAsync(july, turno, 1, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Comparacion when Eligio(OpcionA):
                await ElegirAsync(july, turno, 2, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Comparacion when Eligio(OpcionB):
                await ElegirAsync(july, turno, 1, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Elegida or Pasos.LineaCambiada when Eligio(VerLineas):
            case Pasos.OtroEscenario when Eligio(VerLineas):
                await OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Elegida or Pasos.LineaCambiada when Eligio(VerRequisitos):
                await MostrarRequisitosAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.LineaCambiada when Eligio(SimularConLinea):
                await SimularAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.OtroEscenario:
                await CalcularOtroAsync(july, turno, detectada, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Lineas:
                return await CambiarLineaAsync(july, turno, cancelacion).ConfigureAwait(false);
            default:
                await RepetirAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
        }

        return false;
    }

    internal async Task RepetirAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        switch (c.UltimoPaso)
        {
            case Pasos.Simulada:
                await july.DecirAsync(turno, "¿Qué quieres hacer con esta simulación?", TrasSimular, cancelacion)
                    .ConfigureAwait(false);
                break;
            case Pasos.Comparacion:
                var actual = await SolicitudAsync(c, cancelacion).ConfigureAwait(false);
                var lista = await ComparablesAsync(c, actual, cancelacion).ConfigureAwait(false);
                if (lista.Count < 2)
                {
                    await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
                }
                else
                {
                    await CompararAsync(july, turno, lista[^2], lista[^1], cancelacion).ConfigureAwait(false);
                }

                break;
            case Pasos.Elegida:
                var solicitud = await SolicitudAsync(c, cancelacion).ConfigureAwait(false);
                var elegida = (await ComparablesAsync(c, solicitud, cancelacion).ConfigureAwait(false)).FirstOrDefault(
                    s => s.IdSimulacion == solicitud.IdSimulacionElegida
                );
                await InformarElegidaAsync(july, turno, elegida, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.Lineas:
                await OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
            case Pasos.LineaCambiada:
                await july.DecirAsync(turno, "¿Qué quieres hacer con esta línea?", TrasCambiar, cancelacion)
                    .ConfigureAwait(false);
                break;
            default:
                await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
                break;
        }
    }

    /// <summary>Pasos 37 a 42 y A9: con el monto y el plazo de la solicitud.</summary>
    internal async Task SimularAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var solicitud = await SolicitudAsync(turno.Conversacion, cancelacion).ConfigureAwait(false);
        await CalcularAsync(july, turno, solicitud, solicitud.Monto!.Value, solicitud.Plazo!.Value, false, cancelacion)
            .ConfigureAwait(false);
    }

    /// <summary>Pasos 53 a 56.</summary>
    internal async Task OfrecerLineasAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var lineas = await catalogo.VigentesAsync(cancelacion).ConfigureAwait(false);
        if (lineas.Count == 0)
        {
            await july.DecirAsync(turno, "Ahora no hay líneas de crédito publicadas.", [PedirAsesor], cancelacion)
                .ConfigureAwait(false);
            return;
        }

        turno.Conversacion.GuardarAvance(Pasos.Lineas);
        var detalle = string.Join('\n', lineas.Select(l => $"- {l.Nombre}: {Porcentaje(l.Tasa)} anual"));
        await july.DecirAsync(
                turno,
                $"Estas son las líneas vigentes:\n{detalle}",
                [.. lineas.Take(10).Select(l => l.Nombre)],
                cancelacion
            )
            .ConfigureAwait(false);
    }

    /// <summary>Pasos 73 a 76 y 61 y 62. <c>null</c> si la línea dejó de estar vigente.</summary>
    internal async Task<string?> RequisitosAsync(
        Conversacion c,
        SolicitudRespuesta solicitud,
        CancellationToken cancelacion
    )
    {
        var prospecto = await prospectos.ObtenerAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
        var requisitos = await catalogo
            .RequisitosAsync(solicitud.Linea, prospecto.CondicionSocio ?? CondicionSocio.PorVerificar, cancelacion)
            .ConfigureAwait(false);
        return requisitos switch
        {
            null => null,
            [] => "Esta línea no tiene documentos publicados; un asesor puede indicártelos.",
            _ => "Esto es lo que debes preparar:\n" + string.Join('\n', requisitos.Select(r => $"- {r}")),
        };
    }

    internal async Task<SolicitudRespuesta> SolicitudAsync(Conversacion c, CancellationToken cancelacion) =>
        await solicitudes.ObtenerAsync(FlujoDos.IdSolicitud(c), cancelacion).ConfigureAwait(false)
        ?? throw new InvalidOperationException("La solicitud no existe.");

    private static string Porcentaje(decimal tasa) =>
        (tasa * 100).ToString("0.##", CultureInfo.InvariantCulture) + " %";

    private static Task CompararAsync(
        AtenderMensajeManejador july,
        Turno turno,
        SimulacionRespuesta a,
        SimulacionRespuesta b,
        CancellationToken cancelacion
    )
    {
        turno.Conversacion.GuardarAvance(Pasos.Comparacion);
        static string Fila(string nombre, SimulacionRespuesta s) =>
            $"{nombre}: {Dinero(s.Monto)} a {s.Plazo} meses, cuota {Dinero(s.CuotaMensual)}, total {Dinero(s.TotalPagar)}";
        return july.DecirAsync(
            turno,
            $"Compáralas:\n{Fila(OpcionA, a)}\n{Fila(OpcionB, b)}",
            TrasComparar,
            cancelacion
        );
    }

    /// <summary>
    /// Las de la línea actual, por fecha. Una alternativa que no se eligió no cuenta: no es un escenario que el
    /// prospecto haya pedido.
    /// </summary>
    private async Task<List<SimulacionRespuesta>> ComparablesAsync(
        Conversacion c,
        SolicitudRespuesta solicitud,
        CancellationToken cancelacion
    )
    {
        var todas = await simulaciones.ListarAsync(FlujoDos.IdSolicitud(c), cancelacion).ConfigureAwait(false);
        return
        [
            .. todas.Where(s =>
                s.Linea == solicitud.Linea
                && (s.Origen != "SUGERIDA" || s.IdSimulacion == solicitud.IdSimulacionElegida)
            ),
        ];
    }

    /// <summary>Pasos 45 a 48: lo que el texto no diga sale de la última simulación.</summary>
    private async Task CalcularOtroAsync(
        AtenderMensajeManejador july,
        Turno turno,
        IntencionRespuesta detectada,
        CancellationToken cancelacion
    )
    {
        // Fuera de estos límites MS-07 respondería 400.
        decimal? monto = detectada.Monto is { } m && decimal.Round(m, 2) > 0 ? decimal.Round(m, 2) : null;
        int? plazo = detectada.Plazo is > 0 and <= short.MaxValue ? detectada.Plazo : null;
        if (monto is null && plazo is null)
        {
            await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        var c = turno.Conversacion;
        var solicitud = await SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        var ultima = (await ComparablesAsync(c, solicitud, cancelacion).ConfigureAwait(false)).LastOrDefault();
        await CalcularAsync(
                july,
                turno,
                solicitud,
                monto ?? ultima?.Monto ?? solicitud.Monto!.Value,
                plazo ?? ultima?.Plazo ?? solicitud.Plazo!.Value,
                true,
                cancelacion
            )
            .ConfigureAwait(false);
    }

    private async Task CalcularAsync(
        AtenderMensajeManejador july,
        Turno turno,
        SolicitudRespuesta solicitud,
        decimal monto,
        int plazo,
        bool comparar,
        CancellationToken cancelacion
    )
    {
        var c = turno.Conversacion;
        var id = AtenderMensajeManejador.IdDeterminista($"simulacion:{turno.IdMensaje}");
        var lista = await ComparablesAsync(c, solicitud, cancelacion).ConfigureAwait(false);

        // En un reintento ya está: recalcular con otra lectura de MS-03 chocaría con la guardada.
        if (!lista.Exists(s => s.IdSimulacion == id))
        {
            var contestacion = await simulaciones
                .CalcularAsync(id, FlujoDos.IdSolicitud(c), solicitud.Linea, monto, plazo, cancelacion)
                .ConfigureAwait(false);
            switch (contestacion.Rechazo?.Codigo)
            {
                case null:
                    lista.Add(contestacion.Valor!);
                    break;
                case "MS07.FUERA_DE_RANGO":
                    await july.DecirAsync(turno, contestacion.Rechazo.Texto, null, cancelacion).ConfigureAwait(false);
                    await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
                    return;
                case "MS07.LINEA_NO_VIGENTE":
                    // Con otro monto no se arregla: la salida es otra línea.
                    await july.DecirAsync(turno, contestacion.Rechazo.Texto, null, cancelacion).ConfigureAwait(false);
                    await OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
                    return;
                default:
                    throw new InvalidOperationException($"MS-07 no calculó: {contestacion.Rechazo.Codigo}.");
            }
        }

        var indice = lista.FindIndex(s => s.IdSimulacion == id);
        if (comparar && indice > 0)
        {
            await CompararAsync(july, turno, lista[indice - 1], lista[indice], cancelacion).ConfigureAwait(false);
            return;
        }

        await MostrarAsync(july, turno, lista[indice], cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 40 a 42.</summary>
    private async Task MostrarAsync(
        AtenderMensajeManejador july,
        Turno turno,
        SimulacionRespuesta s,
        CancellationToken cancelacion
    )
    {
        var tabla = await simulaciones.TablaAsync(s.IdSimulacion, cancelacion).ConfigureAwait(false);
        var texto = new StringBuilder(
            $"Tu cuota mensual sería de {Dinero(s.CuotaMensual)} ({Dinero(s.Monto)} a {s.Plazo} meses, {Porcentaje(s.Tasa)} anual).\n"
        ).Append("Cuota | valor | capital | interés | saldo");
        for (var i = 0; i < tabla.Count; i++)
        {
            var f = tabla[i];
            var fila = string.Create(
                CultureInfo.InvariantCulture,
                $"\n{f.Numero} | {f.Cuota:0.00} | {f.Capital:0.00} | {f.Interes:0.00} | {f.Saldo:0.00}"
            );

            // El margen es para la línea que dice cuántas faltan.
            if (texto.Length + fila.Length > LargoTabla - 40)
            {
                texto.Append(CultureInfo.InvariantCulture, $"\n… y faltan {tabla.Count - i} cuotas.");
                break;
            }

            texto.Append(fila);
        }

        turno.Conversacion.GuardarAvance(Pasos.Simulada);
        await july.DecirAsync(turno, texto.ToString(), TrasSimular, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 43 y 44.</summary>
    private async Task MostrarCostoAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var solicitud = await SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        if ((await ComparablesAsync(c, solicitud, cancelacion).ConfigureAwait(false)) is not [.., var s])
        {
            await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        await july.DecirAsync(
                turno,
                $"Costo total del crédito:\nMonto: {Dinero(s.Monto)}\nIntereses: {Dinero(s.Intereses)}\nSeguros: {Dinero(s.Seguros)} (por definir)\nCargos: {Dinero(s.Cargos)} (por definir)\nTotal a pagar: {Dinero(s.TotalPagar)}",
                TrasSimular,
                cancelacion
            )
            .ConfigureAwait(false);
    }

    /// <summary>Pasos 49 a 52 y A7. <paramref name="desdeElFinal"/>: 1 es la última (B), 2 la penúltima (A).</summary>
    private async Task ElegirAsync(
        AtenderMensajeManejador july,
        Turno turno,
        int desdeElFinal,
        CancellationToken cancelacion
    )
    {
        var c = turno.Conversacion;
        var solicitud = await SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        var lista = await ComparablesAsync(c, solicitud, cancelacion).ConfigureAwait(false);
        if (lista.Count < desdeElFinal)
        {
            await PedirCondicionesAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        var elegida = lista[^desdeElFinal];
        await solicitudes.ElegirAsync(FlujoDos.IdSolicitud(c), elegida.IdSimulacion, cancelacion).ConfigureAwait(false);
        await InformarElegidaAsync(july, turno, elegida, cancelacion).ConfigureAwait(false);
    }

    private async Task MostrarRequisitosAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var solicitud = await SolicitudAsync(c, cancelacion).ConfigureAwait(false);
        if (await RequisitosAsync(c, solicitud, cancelacion).ConfigureAwait(false) is not { } texto)
        {
            await july.DecirAsync(turno, "Esa línea ya no está vigente.", null, cancelacion).ConfigureAwait(false);
            await OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
            return;
        }

        var opciones = c.UltimoPaso == Pasos.Elegida ? TrasElegir : TrasCambiar;
        await july.DecirAsync(turno, texto, opciones, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pasos 57 a 60 y A8.</summary>
    private async Task<bool> CambiarLineaAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        var c = turno.Conversacion;
        var lineas = await catalogo.VigentesAsync(cancelacion).ConfigureAwait(false);
        var linea = lineas.FirstOrDefault(l =>
            AtenderMensajeManejador.Es(turno.Eleccion, l.Nombre) || AtenderMensajeManejador.Es(turno.Eleccion, l.Codigo)
        );
        if (linea is null)
        {
            await OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
            return false;
        }

        var solicitud = await solicitudes.ObtenerAsync(FlujoDos.IdSolicitud(c), cancelacion).ConfigureAwait(false);
        if (solicitud?.Linea == linea.Codigo && solicitud.IdSimulacionElegida is not null)
        {
            c.CambiarLinea(linea.Codigo);
            await RepetirElegidaAsync(july, turno, cancelacion).ConfigureAwait(false);
            return false;
        }

        if (solicitud?.Linea != linea.Codigo)
        {
            var idLead = solicitud?.IdLead
                ?? (
                    await leads
                        .RegistrarAsync(c.IdProspecto, c.IdConversacion, c.LineaPropuesta!, c.Necesidad!, cancelacion)
                        .ConfigureAwait(false)
                ).IdLead;
            var rechazo = await leads.ElegirLineaAsync(idLead, linea.Codigo, cancelacion).ConfigureAwait(false);
            if (rechazo is null && solicitud is not null)
            {
                var cambio = await solicitudes
                    .CambiarLineaAsync(FlujoDos.IdSolicitud(c), linea.Codigo, cancelacion)
                    .ConfigureAwait(false);
                rechazo = cambio.Rechazo;
                if (cambio.Valor?.Motivo is { } motivo)
                {
                    await july.DecirAsync(turno, motivo, null, cancelacion).ConfigureAwait(false);
                }
            }

            if (rechazo is not null)
            {
                if (rechazo.Codigo.EndsWith("LINEA_NO_VIGENTE", StringComparison.Ordinal))
                {
                    await july.DecirAsync(turno, rechazo.Texto, null, cancelacion).ConfigureAwait(false);
                    await OfrecerLineasAsync(july, turno, cancelacion).ConfigureAwait(false);
                }
                else
                {
                    await july.DecirAsync(turno, rechazo.Texto, [PedirAsesor], cancelacion).ConfigureAwait(false);
                }

                return false;
            }
        }

        c.CambiarLinea(linea.Codigo);
        if (solicitud is null)
        {
            return true;
        }

        var condiciones = await catalogo.ObtenerAsync(linea.Codigo, cancelacion).ConfigureAwait(false);
        c.GuardarAvance(Pasos.LineaCambiada);
        await july.DecirAsync(
                turno,
                $"{linea.Nombre}: tasa de {Porcentaje(condiciones.Tasa)} anual y plazos de {string.Join(", ", condiciones.Plazos)} meses.",
                TrasCambiar,
                cancelacion
            )
            .ConfigureAwait(false);
        return false;
    }

    private Task RepetirElegidaAsync(AtenderMensajeManejador july, Turno turno, CancellationToken cancelacion)
    {
        turno.Conversacion.GuardarAvance(Pasos.Elegida);
        return RepetirAsync(july, turno, cancelacion);
    }
}
