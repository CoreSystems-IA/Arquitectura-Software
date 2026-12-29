using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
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

namespace July.Services.Auditoria.TestShared;

public static class Datos
{
    /// <summary>Lo que nunca puede llegar a la bitácora.</summary>
    public const string Contenido = "mi cédula es 1100000001";

    public const string Telefono = "VEVMRUZPTk8tQ0lGUkFETw==";

    public static readonly string Huella = new('a', 64);

    public static readonly DateTimeOffset Ahora = new(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Uno de cada <see cref="IntegrationEvent"/> de July, con identificadores nuevos salvo los dados.</summary>
    public static IReadOnlyList<IntegrationEvent> Muestras(Guid? lead = null)
    {
        var (idLead, prospecto, conversacion) = (lead ?? Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (solicitud, simulacion, cita) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (mensaje, asesor) = (Guid.NewGuid(), Guid.NewGuid());
        return
        [
            Recibido(mensaje),
            new EnviarMensaje(
                mensaje,
                conversacion,
                TipoCanal.Web,
                Telefono,
                Huella,
                TipoMensaje.Texto,
                Contenido,
                [],
                []
            ),
            new MensajeEntregado(mensaje, conversacion, TipoCanal.Web, Ahora),
            new ConversacionIniciada(conversacion, prospecto, TipoCanal.Whatsapp),
            new IntencionDetectada(conversacion, Intencion.Credito, "MICRO"),
            new ConsentimientoAceptado(prospecto, "v1", TipoCanal.Whatsapp),
            new SocioReconocido(prospecto, CondicionSocio.Socio, new DateOnly(2020, 1, 1)),
            new LeadRegistrado(idLead, prospecto, conversacion, "MICRO", EstadoLead.Nuevo),
            new IdentidadValidada(prospecto),
            new SimulacionCalculada(simulacion, solicitud, "MICRO", "v1", 1000m, 12, 90.5m, 1086m),
            new EscenarioElegido(solicitud, idLead, simulacion),
            new SolicitudConfirmada(solicitud, idLead, prospecto, "MICRO"),
            new PrecalificacionEmitida(idLead, solicitud, ResultadoPrecalificacion.ARevisar, "v1")
            {
                IdSimulacion = simulacion,
                CapacidadPago = 210m,
                Factores = [Contenido],
            },
            new CasoRevisionAbierto(solicitud, idLead, "REV-1"),
            new LeadPrecalificado(idLead, prospecto, conversacion, "MICRO", ResultadoPrecalificacion.Apto),
            new CitaReservada(cita, idLead, "LOJA", Ahora),
            new CitaReprogramada(cita, idLead, "LOJA", Ahora.AddDays(1)),
            new CitaConfirmada(cita, idLead, "LOJA", Ahora.AddDays(1)),
            new AsignacionAceptada(idLead, conversacion, asesor),
            new FichaGenerada(idLead, prospecto, conversacion, "MICRO"),
            new PrioridadCalculada(idLead, Prioridad.Caliente, Guid.NewGuid()),
            new PlazoAtencionVencido(idLead, asesor, Ahora),
            new LeadAsignado(idLead, prospecto, conversacion, asesor, Guid.NewGuid(), Ahora),
            new LeadCerrado(idLead, conversacion, prospecto, asesor, EstadoLead.Perdido),
            new CitaAtendida(cita, idLead, "LOJA", Ahora, asesor),
            new SolicitudEnResolucion(solicitud, idLead, asesor),
            new SolicitudResuelta(solicitud, idLead, EstadoSolicitud.Negada, asesor),
            new RecordatorioVencido(Guid.NewGuid(), idLead, "LOJA", Ahora),
            new RecordatorioSinRespuesta(Guid.NewGuid(), idLead, "LOJA", Ahora),
            new ReactivacionSolicitada(idLead, conversacion, Guid.NewGuid(), 1, Ahora, "LOJA"),
            new ReactivacionesAgotadas(idLead, asesor),
            new AsesorAsignado(idLead, asesor, Guid.NewGuid(), Ahora, Ahora.AddHours(1)),
            new LeadSincronizado(idLead, prospecto, conversacion, "MICRO", EstadoLead.Precalificado)
            {
                IdCrm = "CRM-1",
            },
            new SincronizacionFallida(idLead, prospecto, conversacion, "MICRO", EstadoLead.Precalificado),
            new ConversacionDerivada(conversacion, prospecto, TipoCanal.Whatsapp),
            new ConversacionAbandonada(conversacion, prospecto, TipoCanal.Whatsapp, "2·24e"),
            new ConversacionRetomada(conversacion, prospecto, TipoCanal.Whatsapp, "2·24e"),
            new ConsentimientoRetirado(prospecto, "v1", TipoCanal.Whatsapp),
            new ValorPublicado(Guid.NewGuid(), "tasaMicro", "15.60", "v2", Guid.NewGuid(), Guid.NewGuid()),
            new CatalogoPublicado("MICRO", Guid.NewGuid(), "v2", 0.156m),
            new EnviarAviso { RolDestino = RolColaborador.Asesor, Contenido = Contenido },
            new NotificacionEnviada(Guid.NewGuid(), RolColaborador.Asesor, null, null, 1),
            new NotificacionFallida(Guid.NewGuid(), null, asesor, null, 5),
        ];
    }

    public static MensajeRecibido Recibido(Guid id, TipoCanal canal = TipoCanal.Whatsapp) =>
        new(id, "wamid.1", canal, Telefono, Huella, TipoMensaje.Texto, Contenido, [], [], Ahora, null, null)
        {
            Id = id,
        };

    public static byte[] Cable(IntegrationEvent evento) =>
        JsonSerializer.SerializeToUtf8Bytes(evento, evento.GetType(), JsonSerializerOptions.Web);

    public static EventoAuditado Traducido(IntegrationEvent evento) =>
        Traduccion.Traducir(evento.ClaveEnrutamiento, Cable(evento));
}

/// <summary>La bitácora sin base: encadena al agregar, como hace el DbContext al guardar.</summary>
public sealed class BitacoraEnMemoria : IBitacoraRepositorio
{
    public List<EventoBitacora> Eventos { get; } = [];

    public HashSet<Vinculo> Vinculos { get; } = [];

    public void Agregar(IEnumerable<EventoBitacora> eventos, IEnumerable<Vinculo> vinculos)
    {
        foreach (var evento in eventos)
        {
            var ultimo = Eventos.LastOrDefault();
            var anterior = Eventos
                .LastOrDefault(e =>
                    e.Entidad == evento.Entidad && e.IdEntidad == evento.IdEntidad && e.Atributo == evento.Atributo
                )
                ?.ValorNuevo;
            evento.Encadenar(ultimo?.Secuencia ?? 0, ultimo?.Hash, anterior);
            Eventos.Add(evento);
        }

        Vinculos.UnionWith(vinculos);
    }

    /// <summary>Anota un evento de integración tal como lo haría el consumidor.</summary>
    public void Anotar(params IntegrationEvent[] eventos)
    {
        foreach (var traducido in eventos.Select(Datos.Traducido))
        {
            Agregar(
                traducido.Anotaciones.Select(a => EventoBitacora.Anotar(a, traducido.OcurridoEn)),
                traducido.Vinculos
            );
        }
    }

    public Task<IReadOnlyList<EventoBitacora>> ListarAsync(
        FiltroBitacora filtro,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Lista(
            EnRango(filtro.Desde, filtro.Hasta)
                .Where(e =>
                    e.Secuencia > filtro.DespuesDe
                    && (filtro.Entidad is null || e.Entidad == filtro.Entidad)
                    && (filtro.IdEntidad is null || e.IdEntidad == filtro.IdEntidad)
                )
                .OrderBy(e => e.Secuencia)
                .Take(maximo)
        );

    public Task<IReadOnlyList<Vinculo>> HijosAsync(
        string entidadPadre,
        IReadOnlyList<Guid> idsPadre,
        CancellationToken cancelacion
    ) => Lista(Vinculos.Where(v => v.EntidadPadre == entidadPadre && idsPadre.Contains(v.IdPadre)));

    public Task<IReadOnlyList<EventoBitacora>> DeAsync(IReadOnlyList<Guid> ids, CancellationToken cancelacion) =>
        Lista(Eventos.Where(e => ids.Contains(e.IdEntidad)).OrderBy(e => e.OcurridoEn).ThenBy(e => e.Secuencia));

    public Task<int> ContarAsync(
        string entidad,
        string atributo,
        IReadOnlyList<string>? valores,
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        CancellationToken cancelacion
    ) =>
        Task.FromResult(
            EnRango(desde, hasta)
                .Where(e =>
                    e.Entidad == entidad
                    && e.Atributo == atributo
                    && (valores is null || valores.Contains(e.ValorNuevo!))
                )
                .Select(e => e.IdEntidad)
                .Distinct()
                .Count()
        );

    public Task<int> ContarLeadsConCitaAsync(
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        CancellationToken cancelacion
    ) =>
        Task.FromResult(
            Vinculos
                .Where(v => v.Entidad == "Cita" && EnRango(desde, hasta).Any(e => e.IdEntidad == v.IdEntidad))
                .Select(v => v.IdPadre)
                .Distinct()
                .Count()
        );

    private static Task<IReadOnlyList<T>> Lista<T>(IEnumerable<T> filas) =>
        Task.FromResult<IReadOnlyList<T>>([.. filas]);

    private IEnumerable<EventoBitacora> EnRango(DateTimeOffset? desde, DateTimeOffset? hasta) =>
        Eventos.Where(e => !(e.OcurridoEn < desde) && !(e.OcurridoEn > hasta));
}
