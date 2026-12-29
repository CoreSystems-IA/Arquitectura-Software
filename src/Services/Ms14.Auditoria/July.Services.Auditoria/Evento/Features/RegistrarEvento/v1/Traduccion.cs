using System.Globalization;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Auditoria.Models;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Canales;
using July.Services.Shared.Catalogo;
using July.Services.Shared.Comprension;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Precalificacion;
using July.Services.Shared.Prospectos;
using July.Services.Shared.Simulaciones;
using July.Services.Shared.Solicitudes;

namespace July.Services.Auditoria.Features.RegistrarEvento.V1;

/// <summary>Un evento ya traducido: es lo que procesa el consumidor.</summary>
public sealed record EventoAuditado(string Clave, IReadOnlyList<Anotacion> Anotaciones, IReadOnlyList<Vinculo> Vinculos)
    : IntegrationEvent
{
    public override string ClaveEnrutamiento => Clave;
}

/// <summary>
/// La tabla de traducción: clave de enrutamiento → filas de la bitácora (entidad, id, atributo, valor, método,
/// paso de CU-08, capacidad y agente) y vínculos. Nunca copia contenidos, teléfonos ni huellas.
/// </summary>
public static class Traduccion
{
    private const string Lead = "Lead";
    private const string Prospecto = "Prospecto";
    private const string Conversacion = "Conversacion";
    private const string Solicitud = "SolicitudCredito";
    private const string Simulacion = "Simulacion";
    private const string Cita = "Cita";
    private const string Mensaje = "Mensaje";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    private static readonly Dictionary<string, Func<JsonElement, Resultado>> Tabla = new()
    {
        // Comandos: no son algo que haya pasado.
        ["ms01.enviar-mensaje"] = _ => new([]),
        ["ms13.enviar-aviso"] = _ => new([]),
        [MensajeRecibido.Clave] = De<MensajeRecibido>(e =>
        {
            var web = e.Canal == TipoCanal.Web;
            return new([
                new(
                    Mensaje,
                    e.IdMensaje,
                    "tipo",
                    ValorCls.De(e.Tipo),
                    "Canal.recibir",
                    web ? "1·3a" : "1·1",
                    web ? "1.1.1.2" : "1.1.1.1",
                    TipoAgente.Prospecto,
                    IdMensajeOrigen: e.IdMensaje
                ),
            ]);
        }),
        [MensajeEntregado.Clave] = De<MensajeEntregado>(e =>
            new([
                new(
                    Mensaje,
                    e.IdMensaje,
                    "fechaHora",
                    Fecha(e.FechaHora),
                    "Canal.enviar",
                    "1·11",
                    "1.1.2.1",
                    TipoAgente.Canal
                ),
            ])
        ),
        ["ms02.conversacion-iniciada"] = De<ConversacionIniciada>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Conversacion,
                    e.IdConversacion,
                    atributo,
                    valor,
                    "Conversacion.registrarMensaje",
                    "1·5",
                    "1.1.2.1",
                    TipoAgente.July
                );
            return new([Fila("canal", ValorCls.De(e.Canal)), Fila("estado", ValorCls.De(EstadoConversacion.Activa))]);
        }),
        ["ms02.conversacion-derivada"] = De<ConversacionDerivada>(e =>
            new([
                Estado(
                    e.IdConversacion,
                    EstadoConversacion.Derivada,
                    "Conversacion.traspasar",
                    "1·28f",
                    "1.2.1.3",
                    TipoAgente.July
                ),
            ])
        ),
        ["ms02.conversacion-abandonada"] = De<ConversacionAbandonada>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Conversacion,
                    e.IdConversacion,
                    atributo,
                    valor,
                    "Conversacion.marcarAbandonada",
                    "2·25e",
                    "2.1.2.3",
                    TipoAgente.Temporizador
                );
            return new([Fila("estado", ValorCls.De(EstadoConversacion.Abandonada)), Fila("ultimoPaso", e.UltimoPaso)]);
        }),
        ["ms02.conversacion-retomada"] = De<ConversacionRetomada>(e =>
            new([
                Estado(
                    e.IdConversacion,
                    EstadoConversacion.Activa,
                    "Conversacion.retomar",
                    "2·32e",
                    "2.1.2.2",
                    TipoAgente.Prospecto
                ),
            ])
        ),
        // Catálogo y parámetros no son de los tres flujos: sin capacidad.
        ["ms02.valor-publicado"] = De<ValorPublicado>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    "Parametro",
                    e.IdParametro,
                    atributo,
                    valor,
                    "Parametro.publicar",
                    "2·10p",
                    null,
                    TipoAgente.Colaborador,
                    e.AprobadoPor
                );
            return new([
                Fila("valor", e.Valor),
                Fila("version", e.Version),
                Fila("publicadoPor", e.PublicadoPor.ToString()),
            ]);
        }),
        [IntencionDetectada.Clave] = De<IntencionDetectada>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Conversacion,
                    e.IdConversacion,
                    atributo,
                    valor,
                    "LineaCredito.buscar",
                    "1·26",
                    "1.2.2.1",
                    TipoAgente.July
                );
            var intencion = Fila("intencion", ValorCls.De(e.Intencion));
            return new(e.LineaCodigo is { } linea ? [intencion, Fila("lineaCredito", linea)] : [intencion]);
        }),
        // Sin capacidad por ser del catálogo; el evento no dice quién publicó.
        ["ms08.catalogo-publicado"] = De<CatalogoPublicado>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    "LineaCredito",
                    e.IdLineaVersion,
                    atributo,
                    valor,
                    "LineaCredito.publicar",
                    null,
                    null,
                    TipoAgente.July
                );
            return new([Fila("codigo", e.Codigo), Fila("version", e.Version), Fila("tasa", Numero(e.Tasa))]);
        }),
        ["ms04.consentimiento-aceptado"] = De<ConsentimientoAceptado>(e =>
            Consentimiento(e.IdProspecto, true, e.VersionAviso, "1·20")
        ),
        ["ms04.consentimiento-retirado"] = De<ConsentimientoRetirado>(e =>
            Consentimiento(e.IdProspecto, false, e.VersionAviso, "1·36k")
        ),
        ["ms04.socio-reconocido"] = De<SocioReconocido>(e =>
            new([
                new(
                    Prospecto,
                    e.IdProspecto,
                    "condicionSocio",
                    ValorCls.De(e.CondicionSocio),
                    "SistemaCore.consultarSocio",
                    "1·30",
                    "1.2.2.2",
                    TipoAgente.SistemaCore
                ),
            ])
        ),
        ["ms04.identidad-validada"] = De<IdentidadValidada>(e =>
            new([
                new(
                    Prospecto,
                    e.IdProspecto,
                    "cedula",
                    "VALIDADA",
                    "SistemaCore.validarCedula",
                    "2·18",
                    "2.1.2.1",
                    TipoAgente.SistemaCore
                ),
            ])
        ),
        ["ms05.lead-registrado"] = De<LeadRegistrado>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(Lead, e.IdLead, atributo, valor, "Lead.registrar", "1·32", "1.2.2.3", TipoAgente.July);
            return new(
                [Fila("estado", ValorCls.De(e.Estado)), Fila("lineaCredito", e.Linea)],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion), (Prospecto, e.IdProspecto))
            );
        }),
        ["ms05.lead-precalificado"] = De<LeadPrecalificado>(e =>
            new(
                [
                    new(
                        Lead,
                        e.IdLead,
                        "estado",
                        ValorCls.De(EstadoLead.Precalificado),
                        "Lead.actualizarEstado",
                        "2·68",
                        "2.3.1.1",
                        TipoAgente.July
                    ),
                ],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion), (Prospecto, e.IdProspecto))
            )
        ),
        [PrecalificacionEmitida.Clave] = De<PrecalificacionEmitida>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Solicitud,
                    e.IdSolicitud,
                    atributo,
                    valor,
                    "SolicitudCredito.precalificar",
                    "2·68",
                    "2.3.1.3",
                    TipoAgente.July
                );
            IReadOnlyList<Vinculo> vinculos = DeLead(e.IdLead, (Solicitud, e.IdSolicitud));
            return new(
                [Fila("resultado", ValorCls.De(e.Resultado)), Fila("versionReglas", e.VersionReglas)],
                e.IdSimulacion is { } s ? [.. vinculos, DeSolicitud(s, e.IdSolicitud)] : vinculos
            );
        }),
        ["ms09.caso-revision-abierto"] = De<CasoRevisionAbierto>(e =>
            new(
                [
                    new(
                        Solicitud,
                        e.IdSolicitud,
                        "numeroCasoRevision",
                        e.NumeroCaso,
                        "SolicitudCredito.derivarARevision",
                        "2·70k",
                        "2.3.1.3",
                        TipoAgente.July
                    ),
                ],
                DeLead(e.IdLead, (Solicitud, e.IdSolicitud))
            )
        ),
        ["ms07.simulacion-calculada"] = De<SimulacionCalculada>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Simulacion,
                    e.IdSimulacion,
                    atributo,
                    valor,
                    "Simulacion.calcular",
                    "2·38",
                    "2.2.1.1",
                    TipoAgente.July
                );
            return new(
                [
                    Fila("monto", Numero(e.Monto)),
                    Fila("plazo", e.Plazo.ToString(CultureInfo.InvariantCulture)),
                    Fila("cuotaMensual", Numero(e.CuotaMensual)),
                    Fila("totalPagar", Numero(e.TotalPagar)),
                ],
                [DeSolicitud(e.IdSimulacion, e.IdSolicitud)]
            );
        }),
        ["ms06.solicitud-confirmada"] = De<SolicitudConfirmada>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Solicitud,
                    e.IdSolicitud,
                    atributo,
                    valor,
                    "SolicitudCredito.actualizarEstado",
                    "2·32",
                    "2.1.1.1",
                    TipoAgente.Prospecto
                );
            return new(
                [Fila("estado", ValorCls.De(EstadoSolicitud.Confirmada)), Fila("lineaCredito", e.Linea)],
                DeLead(e.IdLead, (Solicitud, e.IdSolicitud), (Prospecto, e.IdProspecto))
            );
        }),
        ["ms06.escenario-elegido"] = De<EscenarioElegido>(e =>
            new(
                [
                    new(
                        Solicitud,
                        e.IdSolicitud,
                        "simulacionElegida",
                        e.IdSimulacion.ToString(),
                        "Simulacion.elegir",
                        "2·50",
                        "2.2.1.3",
                        TipoAgente.Prospecto
                    ),
                ],
                [.. DeLead(e.IdLead, (Solicitud, e.IdSolicitud)), DeSolicitud(e.IdSimulacion, e.IdSolicitud)]
            )
        ),
        ["ms10.cita-reservada"] = De<CitaReservada>(e =>
            DeCita(e.IdCita, e.IdLead, e.Agencia, e.FechaHora, EstadoCita.Reservada, "Cita.reservar", "2·82", "2.3.2.3")
        ),
        ["ms10.cita-reprogramada"] = De<CitaReprogramada>(e =>
            DeCita(
                e.IdCita,
                e.IdLead,
                e.Agencia,
                e.FechaHora,
                EstadoCita.Reprogramada,
                "Cita.reprogramar",
                "3·35g",
                "3.2.2.2"
            )
        ),
        ["ms10.cita-confirmada"] = De<CitaConfirmada>(e =>
            DeCita(
                e.IdCita,
                e.IdLead,
                e.Agencia,
                e.FechaHora,
                EstadoCita.Confirmada,
                "Cita.actualizarEstado",
                "3·33",
                "3.2.2.2"
            )
        ),
        [CitaAtendida.Clave] = De<CitaAtendida>(e =>
            DeCita(
                e.IdCita,
                e.IdLead,
                e.Agencia,
                e.FechaHora,
                EstadoCita.Atendida,
                "Cita.actualizarEstado",
                "3·37",
                "3.2.2.2",
                TipoAgente.Colaborador,
                e.IdColaborador
            )
        ),
        [SolicitudEnResolucion.Clave] = De<SolicitudEnResolucion>(e =>
            DeResolucion(e.IdSolicitud, e.IdLead, EstadoSolicitud.EnResolucion, "3·43", e.IdColaborador)
        ),
        [SolicitudResuelta.Clave] = De<SolicitudResuelta>(e =>
            DeResolucion(e.IdSolicitud, e.IdLead, e.Estado, "3·47", e.IdColaborador)
        ),
        [RecordatorioVencido.Clave] = De<RecordatorioVencido>(e =>
            DeRecordatorio(e.IdCita, e.IdLead, "recordatorio", "VENCIDO", "3·28")
        ),
        [RecordatorioSinRespuesta.Clave] = De<RecordatorioSinRespuesta>(e =>
            DeRecordatorio(e.IdCita, e.IdLead, "respuesta", "SIN_RESPUESTA", "3·32e")
        ),
        [ReactivacionSolicitada.Clave] = De<ReactivacionSolicitada>(e =>
            new(
                [
                    new(
                        Lead,
                        e.IdLead,
                        "intentosReactivacion",
                        e.Intento.ToString(CultureInfo.InvariantCulture),
                        "Lead.reactivar",
                        "3·33e",
                        "3.2.2.1",
                        TipoAgente.July
                    ),
                ],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion), (Cita, e.IdCita))
            )
        ),
        [ReactivacionesAgotadas.Clave] = De<ReactivacionesAgotadas>(e =>
            new([
                new(
                    Lead,
                    e.IdLead,
                    "reactivaciones",
                    "AGOTADAS",
                    "Lead.reactivar",
                    "3·35f",
                    "3.2.2.1",
                    TipoAgente.July
                ),
            ])
        ),
        [FichaGenerada.Clave] = De<FichaGenerada>(e =>
            new(
                [new(Lead, e.IdLead, "ficha", "GENERADA", "Lead.generarFicha", "3·5", "3.1.1.1", TipoAgente.July)],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion), (Prospecto, e.IdProspecto))
            )
        ),
        [PrioridadCalculada.Clave] = De<PrioridadCalculada>(e =>
            new([
                new(
                    Lead,
                    e.IdLead,
                    "prioridad",
                    ValorCls.De(e.Prioridad),
                    "Lead.priorizar",
                    "3·3",
                    "3.1.1.2",
                    TipoAgente.July
                ),
            ])
        ),
        [LeadSincronizado.Clave] = De<LeadSincronizado>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(Lead, e.IdLead, atributo, valor, "Lead.vincularCRM", "3·11", "3.1.2.1", TipoAgente.July);
            var crm = Fila("crm", "SINCRONIZADO");
            return new(e.IdCrm is { } idCrm ? [crm, Fila("idCRM", idCrm)] : [crm]);
        }),
        [SincronizacionFallida.Clave] = De<SincronizacionFallida>(e =>
            new([
                new(
                    Lead,
                    e.IdLead,
                    "crm",
                    "FALLIDO",
                    "CRMCooperativa.sincronizarLead",
                    "3·11c",
                    "3.1.2.3",
                    TipoAgente.July
                ),
            ])
        ),
        [AsesorAsignado.Clave] = De<AsesorAsignado>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(Lead, e.IdLead, atributo, valor, "Lead.asignar", "3·15", "3.2.1.1", TipoAgente.July);
            return new([Fila("estado", ValorCls.De(EstadoLead.Asignado)), Fila("asesor", e.IdAsesor.ToString())]);
        }),
        [AsignacionAceptada.Clave] = De<AsignacionAceptada>(e =>
        {
            Anotacion Fila(string atributo, string valor) =>
                new(
                    Lead,
                    e.IdLead,
                    atributo,
                    valor,
                    "Lead.aceptarAsignacion",
                    "3·19",
                    "3.2.1.3",
                    TipoAgente.Colaborador,
                    e.IdAsesor
                );
            return new(
                [Fila("estado", ValorCls.De(EstadoLead.EnGestion)), Fila("asesor", e.IdAsesor.ToString())],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion))
            );
        }),
        [PlazoAtencionVencido.Clave] = De<PlazoAtencionVencido>(e =>
            new([
                new(
                    Lead,
                    e.IdLead,
                    "plazoAtencion",
                    "VENCIDO",
                    "July.vencerPlazo",
                    "3·18d",
                    "3.2.1.2",
                    TipoAgente.Temporizador
                ),
            ])
        ),
        [LeadAsignado.Clave] = De<LeadAsignado>(e =>
            new(
                [
                    new(
                        Lead,
                        e.IdLead,
                        "fechaAsignacion",
                        Fecha(e.FechaAsignacion),
                        "Lead.asignar",
                        "3·15",
                        "3.2.1.1",
                        TipoAgente.July
                    ),
                ],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion), (Prospecto, e.IdProspecto))
            )
        ),
        [LeadCerrado.Clave] = De<LeadCerrado>(e =>
            new(
                [
                    new(
                        Lead,
                        e.IdLead,
                        "estado",
                        ValorCls.De(e.Estado),
                        "Lead.actualizarEstado",
                        "3·51",
                        "3.2.2.3",
                        TipoAgente.Colaborador,
                        e.IdAsesor
                    ),
                ],
                DeLead(e.IdLead, (Conversacion, e.IdConversacion), (Prospecto, e.IdProspecto))
            )
        ),
        [NotificacionEnviada.Clave] = De<NotificacionEnviada>(e => Aviso(e.IdAviso, "ENVIADO")),
        [NotificacionFallida.Clave] = De<NotificacionFallida>(e => Aviso(e.IdAviso, "FALLIDO")),
    };

    /// <summary>Las claves que se saben traducir (o descartar).</summary>
    public static IReadOnlyCollection<string> Claves => Tabla.Keys;

    /// <summary>
    /// Lanza si la clave no se conoce o el JSON no se puede leer: el mensaje va a fallidos en vez de perderse.
    /// </summary>
    public static EventoAuditado Traducir(string clave, ReadOnlySpan<byte> cuerpo)
    {
        var json = JsonSerializer.Deserialize<JsonElement>(cuerpo);
        if (!Tabla.TryGetValue(clave, out var traducir))
        {
            throw new InvalidOperationException($"MS-14 no sabe traducir la clave '{clave}'.");
        }

        // Sin el identificador del emisor no habría cómo descartar repetidos.
        var id = json.GetProperty("id").GetGuid();
        var ocurridoEn = json.GetProperty("ocurridoEn").GetDateTimeOffset();
        var resultado = traducir(json);
        return new EventoAuditado(clave, resultado.Anotaciones, resultado.Vinculos ?? [])
        {
            Id = id,
            OcurridoEn = ocurridoEn,
        };
    }

    private static Func<JsonElement, Resultado> De<TEvento>(Func<TEvento, Resultado> traducir) =>
        json => traducir(json.Deserialize<TEvento>(Json)!);

    private static Anotacion Estado(
        Guid conversacion,
        EstadoConversacion estado,
        string metodo,
        string paso,
        string capacidad,
        TipoAgente agente
    ) => new(Conversacion, conversacion, "estado", ValorCls.De(estado), metodo, paso, capacidad, agente);

    private static Resultado Consentimiento(Guid prospecto, bool aceptado, string version, string paso)
    {
        Anotacion Fila(string atributo, string valor) =>
            new(
                Prospecto,
                prospecto,
                atributo,
                valor,
                "Prospecto.registrarConsentimiento",
                paso,
                "1.2.1.2",
                TipoAgente.Prospecto
            );
        return new([Fila("consentimientoAceptado", aceptado ? "true" : "false"), Fila("versionAviso", version)]);
    }

    // Sin vínculos: un aviso no es de un lead.
    private static Resultado Aviso(Guid idAviso, string estado) =>
        new([new(Mensaje, idAviso, "estado", estado, "Colaborador.recibir", null, "3.2.1.2", TipoAgente.July)]);

    private static Resultado DeCita(
        Guid cita,
        Guid lead,
        string agencia,
        DateTimeOffset fechaHora,
        EstadoCita estado,
        string metodo,
        string paso,
        string capacidad,
        TipoAgente agente = TipoAgente.Prospecto,
        Guid? colaborador = null
    )
    {
        Anotacion Fila(string atributo, string valor) =>
            new(Cita, cita, atributo, valor, metodo, paso, capacidad, agente, colaborador);
        return new(
            [Fila("estado", ValorCls.De(estado)), Fila("agencia", agencia), Fila("fechaHora", Fecha(fechaHora))],
            DeLead(lead, (Cita, cita))
        );
    }

    private static Resultado DeResolucion(
        Guid solicitud,
        Guid lead,
        EstadoSolicitud estado,
        string paso,
        Guid colaborador
    ) =>
        new(
            [
                new(
                    Solicitud,
                    solicitud,
                    "estado",
                    ValorCls.De(estado),
                    "SolicitudCredito.actualizarEstado",
                    paso,
                    "3.2.2.3",
                    TipoAgente.Colaborador,
                    colaborador
                ),
            ],
            DeLead(lead, (Solicitud, solicitud))
        );

    private static Resultado DeRecordatorio(Guid cita, Guid lead, string atributo, string valor, string paso) =>
        new(
            [new(Cita, cita, atributo, valor, "July.vencerPlazo", paso, "3.2.2.1", TipoAgente.Temporizador)],
            DeLead(lead, (Cita, cita))
        );

    private static Vinculo[] DeLead(Guid lead, params (string Entidad, Guid Id)[] hijos) =>
        [.. hijos.Select(h => new Vinculo(h.Entidad, h.Id, Lead, lead))];

    private static Vinculo DeSolicitud(Guid simulacion, Guid solicitud) =>
        new(Simulacion, simulacion, Solicitud, solicitud);

    private static string Numero(decimal valor) => valor.ToString(CultureInfo.InvariantCulture);

    private static string Fecha(DateTimeOffset valor) =>
        valor.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private sealed record Resultado(IReadOnlyList<Anotacion> Anotaciones, IReadOnlyList<Vinculo>? Vinculos = null);
}
