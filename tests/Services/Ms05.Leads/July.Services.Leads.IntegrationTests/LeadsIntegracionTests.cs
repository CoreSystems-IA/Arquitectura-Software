using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Leads.Contracts;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Features.RegistrarLead.V1;
using July.Services.Leads.Models;
using July.Services.Leads.Shared.Data;
using July.Services.Leads.Shared.Extensions;
using July.Services.Leads.TestShared;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Precalificacion;
using July.Services.Shared.Solicitudes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Leads.IntegrationTests;

/// <summary>MS-05 tal como lo compone <c>AddLeads</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class LeadsIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private const string Cola = "ms05-leads.ms09.precalificacion-emitida";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string? _cadena;

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms05");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms05"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms05-leads",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms05-leads",
            }
        );
        builder.AddLeads();
        _host = builder.Build();
        await _host.Services.MigrarAsync<LeadsDbContext>(Cancelacion);

        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^ms05-leads\\.",
            "{\"dead-letter-exchange\":\"july.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.ExchangeDeclareAsync("july.fallidos", ExchangeType.Fanout, durable: true);
            await EscucharAsync(canal, "fallidos", "july.fallidos", string.Empty);
            await EscucharAsync(canal, "prueba.registrado", "july.eventos", "ms05.lead-registrado");
            await EscucharAsync(canal, "prueba.precalificado", "july.eventos", "ms05.lead-precalificado");
        });
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(() => ConsumidorListoAsync());
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task La_migracion_queda_aplicada_y_sin_cambios_de_modelo_pendientes()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<LeadsDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task Todas_las_columnas_van_y_vuelven()
    {
        var lead = Lead.Registrar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('L', Lead.LargoLinea),
            new string('ñ', Lead.LargoNecesidad)
        );
        (await GuardarAsync(lead)).Should().BeTrue();

        var porId = await ConRepositorioAsync(r => r.ObtenerAsync(lead.IdLead, Cancelacion));
        var porConversacion = await ConRepositorioAsync(r =>
            r.BuscarPorConversacionAsync(lead.IdConversacion, Cancelacion)
        );

        porId
            .Should()
            .BeEquivalentTo(lead, o =>
                o.Using<DateTimeOffset>(c => c.Subject.Should().BeCloseTo(c.Expectation, TimeSpan.FromMicroseconds(1)))
                    .WhenTypeIs<DateTimeOffset>()
            );
        porConversacion!.IdLead.Should().Be(lead.IdLead);
        (await ConRepositorioAsync(r => r.ObtenerAsync(Guid.NewGuid(), Cancelacion))).Should().BeNull();
        (await ConRepositorioAsync(r => r.BuscarPorConversacionAsync(Guid.NewGuid(), Cancelacion))).Should().BeNull();
    }

    [Fact]
    public async Task La_captura_y_la_linea_quedan_guardadas_y_dos_escrituras_no_se_pisan()
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        await using var uno = _host.Services.CreateAsyncScope();
        await using var otro = _host.Services.CreateAsyncScope();
        var primero = uno.ServiceProvider.GetRequiredService<ILeadRepositorio>();
        var segundo = otro.ServiceProvider.GetRequiredService<ILeadRepositorio>();
        var a = (await primero.ObtenerAsync(lead.IdLead, Cancelacion))!;
        var b = (await segundo.ObtenerAsync(lead.IdLead, Cancelacion))!;

        a.IniciarCaptura();
        (await primero.GuardarAsync(Cancelacion)).Should().BeTrue();
        b.ElegirLinea("CONSUMO");
        // Leyó NUEVO y ya no lo está: relee.
        (await segundo.GuardarAsync(Cancelacion)).Should().BeFalse();
        b = (await segundo.ObtenerAsync(lead.IdLead, Cancelacion))!;
        b.ElegirLinea("CONSUMO");
        (await segundo.GuardarAsync(Cancelacion)).Should().BeTrue();

        var leido = (await ConRepositorioAsync(r => r.ObtenerAsync(lead.IdLead, Cancelacion)))!;
        (leido.Estado, leido.LineaCodigo).Should().Be((EstadoLead.EnCaptura, "CONSUMO"));
    }

    [Theory]
    [InlineData("ESTADO = 'OTRO'", "CK_LEAD_ESTADO")]
    [InlineData("NECESIDAD = NULL", "NECESIDAD")]
    [InlineData("PRIORIDAD = 'CALIENTE'", "CK_LEAD_PRIORIDAD")]
    [InlineData("CRM_SINCRONIZADO_EN = SYSTIMESTAMP", "CK_LEAD_CRM")]
    [InlineData("ESTADO = 'PERDIDO'", "CK_LEAD_MOTIVO")]
    public async Task Las_restricciones_de_DAT_02_se_aplican(string cambio, string restriccion)
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);

        var actualizar = () => ActualizarAsync(lead.IdLead, cambio);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task El_cierre_y_su_motivo_van_y_vuelven_de_Oracle()
    {
        var lead = Datos.Lead();
        var asesor = Guid.NewGuid();
        lead.RegistrarAsesor(asesor, Guid.NewGuid(), DateTimeOffset.UtcNow);
        lead.AceptarAsignacion(asesor, null);
        await GuardarAsync(lead);

        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ILeadRepositorio>();
        var cargado = (await repositorio.ObtenerAsync(lead.IdLead, Cancelacion))!;
        cargado.ActualizarEstado(EstadoLead.Perdido, "Eligió otra entidad");
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeTrue();

        var leido = await LeerAsync(lead.IdLead);
        (leido.Estado, leido.MotivoCierre).Should().Be((EstadoLead.Perdido, "Eligió otra entidad"));
    }

    [Fact]
    public async Task Una_restriccion_unica_rechaza_el_lead_y_su_evento_y_deja_el_contexto_limpio()
    {
        var primero = Datos.Lead();
        await GuardarAsync(primero);
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ILeadRepositorio>();
        var publicador = alcance.ServiceProvider.GetRequiredService<IEventPublisher>();
        var evento = new EventoPrueba();
        repositorio.Agregar(Datos.Lead(conversacion: primero.IdConversacion));
        await publicador.PublishAsync(evento, Cancelacion);

        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();

        repositorio.Agregar(Datos.Lead());
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeTrue();
        (await ConsultarAsync(c => c.Outbox.AnyAsync(m => m.Id == evento.Id, Cancelacion))).Should().BeFalse();
    }

    [Fact]
    public async Task Dos_registros_simultaneos_de_la_conversacion_dejan_un_lead_y_un_evento()
    {
        var comando = new RegistrarLeadComando(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, Datos.Necesidad);
        // Ninguno guarda hasta que los dos hayan comprobado que no había lead.
        var ambos = new TaskCompletionSource();
        var buscando = 0;
        Task Esperar()
        {
            if (Interlocked.Increment(ref buscando) == 2)
            {
                ambos.SetResult();
            }

            return ambos.Task;
        }

        var resultados = await Task.WhenAll(
            RegistrarAsync(comando, r => new RepositorioIntervenido(r) { TrasBuscar = Esperar }),
            RegistrarAsync(comando, r => new RepositorioIntervenido(r) { TrasBuscar = Esperar })
        );

        resultados[1].Valor.Should().Be(resultados[0].Valor);
        var leads = await ConsultarAsync(c =>
            c.Leads.CountAsync(l => l.IdConversacion == comando.IdConversacion, Cancelacion)
        );
        leads.Should().Be(1);
        (await EventosAsync("ms05.lead-registrado", comando.IdConversacion)).Should().Be(1);
    }

    [Fact]
    public async Task Una_colision_del_numero_de_seguimiento_se_resuelve_con_otro()
    {
        var anterior = Datos.Lead();
        await GuardarAsync(anterior);
        var comando = new RegistrarLeadComando(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, Datos.Necesidad);
        var forzado = false;

        var resultado = await RegistrarAsync(comando, r => new RepositorioIntervenido(r)
        {
            AlAgregar = lead =>
            {
                if (!forzado)
                {
                    forzado = true;
                    typeof(Lead)
                        .GetProperty(nameof(Lead.NumeroSeguimiento))!
                        .SetValue(lead, anterior.NumeroSeguimiento);
                }
            },
        });

        forzado.Should().BeTrue();
        resultado.Valor.NumeroSeguimiento.Should().NotBe(anterior.NumeroSeguimiento);
        (await EventosAsync("ms05.lead-registrado", comando.IdConversacion)).Should().Be(1);
    }

    [Fact]
    public async Task LeadRegistrado_sale_al_broker()
    {
        var comando = new RegistrarLeadComando(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, Datos.Necesidad);

        var resultado = await RegistrarAsync(comando, r => r);

        var evento = await RecibirAsync("prueba.registrado", resultado.Valor.IdLead);
        evento.GetProperty("estado").GetString().Should().Be("NUEVO");
        evento.GetProperty("linea").GetString().Should().Be(Datos.Linea);
    }

    [Fact]
    public async Task PrecalificacionEmitida_entregada_dos_veces_precalifica_y_publica_una()
    {
        var lead = Datos.Lead();
        var fin = Datos.Lead();
        await GuardarAsync(lead);
        await GuardarAsync(fin);
        var evento = Precalificacion(lead.IdLead);

        await PublicarAsync(evento);
        await PublicarAsync(evento);
        // Llega después por la misma cola: cuando está aplicado, la repetición ya se consumió.
        await PublicarAsync(Precalificacion(fin.IdLead));
        await EsperarAsync(async () => await EstadoAsync(fin.IdLead) == EstadoLead.Precalificado);

        (await EstadoAsync(lead.IdLead)).Should().Be(EstadoLead.Precalificado);
        (await EventosAsync("ms05.lead-precalificado", lead.IdConversacion)).Should().Be(1);
        (await ConsultarAsync(c => c.Inbox.CountAsync(m => m.EventoId == evento.Id, Cancelacion))).Should().Be(1);
        var publicado = await RecibirAsync("prueba.precalificado", lead.IdLead);
        publicado.GetProperty("resultado").GetString().Should().Be("APTO");
    }

    [Fact]
    public async Task Una_precalificacion_tardia_se_confirma_sin_cambiar_el_lead()
    {
        var lead = Datos.Lead();
        // PERDIDO exige asesor (CHECK de DAT-02): por el dominio, no con SQL.
        lead.RegistrarAsesor(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        await GuardarAsync(lead);
        await ActualizarAsync(lead.IdLead, "ESTADO = 'PERDIDO', MOTIVO_CIERRE = 'Sin interés'");
        var evento = Precalificacion(lead.IdLead);

        await PublicarAsync(evento);

        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == evento.Id, Cancelacion))
        );
        (await EstadoAsync(lead.IdLead)).Should().Be(EstadoLead.Perdido);
        (await EventosAsync("ms05.lead-precalificado", lead.IdConversacion)).Should().Be(0);
    }

    [Fact]
    public async Task Un_mensaje_anterior_sin_los_campos_de_MS09_se_sigue_leyendo()
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        var id = Guid.NewGuid();

        await PublicarAsync(
            $$"""
            {"id":"{{id}}","ocurridoEn":"2026-12-24T15:00:00+00:00","idLead":"{{lead.IdLead}}",
             "idSolicitud":"{{Guid.NewGuid()}}","resultado":"NO_APTO","versionReglas":"v1"}
            """,
            id
        );

        await EsperarAsync(async () => await EstadoAsync(lead.IdLead) == EstadoLead.Precalificado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sin_lead_o_sin_resultado_el_mensaje_va_a_fallidos(bool sinLead)
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        var evento = Precalificacion(sinLead ? Guid.NewGuid() : lead.IdLead);
        var cuerpo = sinLead
            ? JsonSerializer.Serialize(evento, Json)
            : $"{{\"id\":\"{evento.Id}\",\"idLead\":\"{lead.IdLead}\"}}";

        await PublicarAsync(cuerpo, evento.Id);

        string? fallido = null;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("fallidos", autoAck: true))?.BasicProperties.MessageId
            );
            return fallido == evento.Id.ToString();
        });
        (await EstadoAsync(lead.IdLead)).Should().Be(EstadoLead.Nuevo);
        (await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == evento.Id, Cancelacion))).Should().BeFalse();
    }

    [Fact]
    public async Task La_lista_va_de_lo_mas_nuevo_a_lo_mas_viejo_y_el_cursor_lo_respeta()
    {
        var asesor = Guid.NewGuid();
        var leads = new List<Lead>();
        for (var i = 0; i < 4; i++)
        {
            var lead = Datos.Lead();
            lead.RegistrarAsesor(asesor, Guid.NewGuid(), DateTimeOffset.UtcNow);
            await GuardarAsync(lead);
            leads.Add(lead);
        }

        // Los dos del medio, en el mismo instante: desempata el id.
        await ConsultarAsync(c =>
            c.Database.ExecuteSqlRawAsync(
                "UPDATE MS05.LEAD SET FECHA_REGISTRO = (SELECT FECHA_REGISTRO FROM MS05.LEAD WHERE ID_LEAD = {0}) "
                    + "WHERE ID_LEAD = {1}",
                [leads[1].IdLead.ToByteArray(), leads[2].IdLead.ToByteArray()],
                Cancelacion
            )
        );

        var leidos = new List<Guid>();
        Guid? cursor = null;
        for (var pagina = 0; pagina < 5; pagina++)
        {
            var actual = await ConRepositorioAsync(r => r.ListarAsync(null, asesor, cursor, 1, Cancelacion));
            if (actual.Count == 0)
            {
                break;
            }

            cursor = actual[0].IdLead;
            leidos.Add(actual[0].IdLead);
        }

        leidos.Should().HaveCount(4).And.OnlyHaveUniqueItems();
        (leidos[0], leidos[3]).Should().Be((leads[3].IdLead, leads[0].IdLead));
        leidos.GetRange(1, 2).Should().BeEquivalentTo([leads[1].IdLead, leads[2].IdLead]);
        (await ConRepositorioAsync(r => r.ListarAsync(null, asesor, Guid.NewGuid(), 10, Cancelacion)))
            .Should()
            .BeEmpty();
    }

    [Fact]
    public async Task LeadSincronizado_por_el_broker_guarda_el_idCRM_una_vez()
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        var evento = new LeadSincronizado(
            lead.IdLead,
            lead.IdProspecto,
            lead.IdConversacion,
            lead.LineaCodigo,
            EstadoLead.Nuevo
        )
        {
            IdCrm = $"CRM-{lead.IdLead:N}",
        };
        await EsperarAsync(() => ConsumidorListoAsync("ms05-leads.ms11.lead-sincronizado"));

        await PublicarEventoAsync(evento);
        await PublicarEventoAsync(evento);

        await EsperarAsync(async () => (await LeerAsync(lead.IdLead)).IdCrm == evento.IdCrm);
        (await LeerAsync(lead.IdLead)).CrmSincronizadoEn.Should().NotBeNull();
    }

    [Fact]
    public async Task PrioridadCalculada_y_AsesorAsignado_por_el_broker_quedan_en_el_lead()
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        var ahora = DateTimeOffset.UtcNow;
        var asesor = Guid.NewGuid();
        var nueva = new PrioridadCalculada(lead.IdLead, Prioridad.Caliente, Guid.NewGuid()) { OcurridoEn = ahora };
        var vieja = new PrioridadCalculada(lead.IdLead, Prioridad.Frio, Guid.NewGuid())
        {
            OcurridoEn = ahora.AddMinutes(-1),
        };
        await EsperarAsync(() => ConsumidorListoAsync("ms05-leads.ms11.prioridad-calculada"));
        await EsperarAsync(() => ConsumidorListoAsync("ms05-leads.ms12.asesor-asignado"));

        await PublicarEventoAsync(nueva);
        await PublicarEventoAsync(vieja);
        await PublicarEventoAsync(new AsesorAsignado(lead.IdLead, asesor, Guid.NewGuid(), ahora, ahora.AddHours(1)));

        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == vieja.Id, Cancelacion))
        );
        await EsperarAsync(async () => (await LeerAsync(lead.IdLead)).IdAsesor == asesor);
        var leido = await LeerAsync(lead.IdLead);
        (leido.Prioridad, leido.IdReglaPrioridad).Should().Be((Prioridad.Caliente, (Guid?)nueva.IdRegla));
        var listados = await ConRepositorioAsync(r =>
            r.ListarAsync(EstadoLead.Asignado, asesor, null, 10, Cancelacion)
        );
        listados.Should().ContainSingle().Which.IdLead.Should().Be(lead.IdLead);
        (await ConRepositorioAsync(r => r.ListarAsync(null, asesor, lead.IdLead, 10, Cancelacion))).Should().BeEmpty();
    }

    [Fact]
    public async Task La_aceptacion_adelantada_y_la_asignacion_por_el_broker_dejan_el_lead_en_gestion()
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        var (asesor, regla, fecha) = (Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        var aceptada = new AsignacionAceptada(lead.IdLead, lead.IdConversacion, asesor)
        {
            FechaAsignacion = fecha,
            IdRegla = regla,
        };
        var asignado = new AsesorAsignado(lead.IdLead, asesor, regla, fecha, fecha.AddHours(2));
        await EsperarAsync(() => ConsumidorListoAsync("ms05-leads.ms12.asignacion-aceptada"));
        await EsperarAsync(() => ConsumidorListoAsync("ms05-leads.ms12.asesor-asignado"));

        await PublicarEventoAsync(aceptada);
        await PublicarEventoAsync(asignado);

        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Inbox.CountAsync(m => m.EventoId == aceptada.Id || m.EventoId == asignado.Id))
            == 2
        );
        var leido = await LeerAsync(lead.IdLead);
        (leido.Estado, leido.IdAsesor, leido.IdReglaEnrutamiento)
            .Should()
            .Be((EstadoLead.EnGestion, (Guid?)asesor, (Guid?)regla));
        var asignaciones = await ConsultarAsync(c =>
            c.Outbox.Where(m => m.ClaveEnrutamiento == LeadAsignado.Clave).Select(m => m.Contenido).ToListAsync()
        );
        asignaciones.Should().ContainSingle(c => c.Contains(lead.IdLead.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Paso_33e_la_reactivacion_de_MS12_queda_en_el_lead()
    {
        var lead = Datos.Lead();
        await GuardarAsync(lead);
        var evento = new ReactivacionSolicitada(
            lead.IdLead,
            lead.IdConversacion,
            Guid.NewGuid(),
            2,
            DateTimeOffset.UtcNow.AddDays(1),
            "LOJA"
        );
        await EsperarAsync(() => ConsumidorListoAsync($"ms05-leads.{ReactivacionSolicitada.Clave}"));

        await PublicarEventoAsync(evento);

        await EsperarAsync(async () => (await LeerAsync(lead.IdLead)).IntentosReactivacion == 2);
    }

    [Fact]
    public async Task SolicitudResuelta_por_el_broker_marca_el_lead_solo_si_es_APROBADA()
    {
        var (aprobado, negado) = (Datos.Lead(), Datos.Lead());
        await GuardarAsync(aprobado);
        await GuardarAsync(negado);
        var negada = new SolicitudResuelta(Guid.NewGuid(), negado.IdLead, EstadoSolicitud.Negada, Guid.NewGuid());
        var aprobada = new SolicitudResuelta(Guid.NewGuid(), aprobado.IdLead, EstadoSolicitud.Aprobada, Guid.NewGuid());
        await EsperarAsync(() => ConsumidorListoAsync($"ms05-leads.{SolicitudResuelta.Clave}"));

        await PublicarEventoAsync(negada);
        await PublicarEventoAsync(aprobada);

        await EsperarAsync(async () =>
            await ConsultarAsync(c => c.Inbox.CountAsync(m => m.EventoId == negada.Id || m.EventoId == aprobada.Id))
            == 2
        );
        (await LeerAsync(aprobado.IdLead)).SolicitudAprobada.Should().BeTrue();
        (await LeerAsync(negado.IdLead)).SolicitudAprobada.Should().BeFalse();
    }

    private static PrecalificacionEmitida Precalificacion(Guid idLead) =>
        new(idLead, Guid.NewGuid(), ResultadoPrecalificacion.Apto, "1");

    private static async Task EsperarAsync(Func<Task<bool>> condicion)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "la condición esperada no se cumplió a tiempo");
            await Task.Delay(100, Cancelacion);
        }
    }

    private static async Task EscucharAsync(IChannel canal, string cola, string exchange, string clave)
    {
        await canal.QueueDeclareAsync(cola, durable: true, exclusive: false, autoDelete: false);
        await canal.QueueBindAsync(cola, exchange, clave);
    }

    /// <summary>Saca mensajes de la cola hasta el del lead pedido (las pruebas anteriores dejan otros).</summary>
    private async Task<JsonElement> RecibirAsync(string cola, Guid idLead)
    {
        JsonElement recibido = default;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync(cola, autoAck: true) is { } mensaje)
                {
                    var evento = JsonElement.Parse(mensaje.Body.Span);
                    if (evento.GetProperty("idLead").GetGuid() == idLead)
                    {
                        recibido = evento;
                        break;
                    }
                }
            });
            return recibido.ValueKind == JsonValueKind.Object;
        });
        return recibido;
    }

    private async Task<Lead> LeerAsync(Guid idLead) =>
        (await ConRepositorioAsync(r => r.ObtenerAsync(idLead, Cancelacion)))!;

    private Task PublicarEventoAsync(IntegrationEvent evento) =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                evento.ClaveEnrutamiento,
                mandatory: true,
                new BasicProperties { MessageId = evento.Id.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(evento, evento.GetType(), Json),
                Cancelacion
            )
        );

    private Task PublicarAsync(PrecalificacionEmitida evento) =>
        PublicarAsync(JsonSerializer.Serialize(evento, Json), evento.Id);

    private Task PublicarAsync(string cuerpo, Guid id) =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                PrecalificacionEmitida.Clave,
                mandatory: true,
                new BasicProperties { MessageId = id.ToString() },
                Encoding.UTF8.GetBytes(cuerpo),
                Cancelacion
            )
        );

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    private async Task<bool> ConsumidorListoAsync(string cola = Cola)
    {
        var consumidores = 0u;
        try
        {
            await ConCanalAsync(async canal =>
                consumidores = (await canal.QueueDeclarePassiveAsync(cola)).ConsumerCount
            );
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return false;
        }

        return consumidores > 0;
    }

    private async Task<T> ConsultarAsync<T>(Func<LeadsDbContext, Task<T>> consulta)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<LeadsDbContext>());
    }

    private async Task<T> ConRepositorioAsync<T>(Func<ILeadRepositorio, Task<T>> accion)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await accion(alcance.ServiceProvider.GetRequiredService<ILeadRepositorio>());
    }

    private Task<bool> GuardarAsync(Lead lead) =>
        ConRepositorioAsync(r =>
        {
            r.Agregar(lead);
            return r.GuardarAsync(Cancelacion);
        });

    private async Task<Result<LeadDto>> RegistrarAsync(
        RegistrarLeadComando comando,
        Func<ILeadRepositorio, ILeadRepositorio> intervenir
    )
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var manejador = new RegistrarLeadManejador(
            intervenir(servicios.GetRequiredService<ILeadRepositorio>()),
            servicios.GetRequiredService<IEventPublisher>()
        );
        return await manejador.HandleAsync(comando, Cancelacion);
    }

    private Task<EstadoLead> EstadoAsync(Guid idLead) =>
        ConsultarAsync(c => c.Leads.Where(l => l.IdLead == idLead).Select(l => l.Estado).SingleAsync(Cancelacion));

    private async Task<int> EventosAsync(string clave, Guid idConversacion)
    {
        var contenidos = await ConsultarAsync(c =>
            c.Outbox.Where(m => m.ClaveEnrutamiento == clave).Select(m => m.Contenido).ToListAsync(Cancelacion)
        );
        return contenidos.Count(t => t.Contains(idConversacion.ToString(), StringComparison.Ordinal));
    }

    private async Task ActualizarAsync(Guid idLead, string cambio)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<LeadsDbContext>();
#pragma warning disable EF1002 // El cambio es una constante de la prueba.
        await contexto.Database.ExecuteSqlRawAsync(
            $"UPDATE LEAD SET {cambio} WHERE ID_LEAD = {{0}}",
            [idLead.ToByteArray()],
            Cancelacion
        );
#pragma warning restore EF1002
    }

    private sealed record EventoPrueba : IntegrationEvent
    {
        public override string ClaveEnrutamiento => "prueba.evento";
    }

    private sealed class RepositorioIntervenido(ILeadRepositorio real) : ILeadRepositorio
    {
        public Func<Task>? TrasBuscar { get; init; }

        public Action<Lead>? AlAgregar { get; init; }

        private bool _buscado;

        public Task<Lead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
            real.ObtenerAsync(idLead, cancelacion);

        public async Task<Lead?> BuscarPorConversacionAsync(Guid idConversacion, CancellationToken cancelacion)
        {
            var lead = await real.BuscarPorConversacionAsync(idConversacion, cancelacion);
            if (!_buscado && TrasBuscar is not null)
            {
                _buscado = true;
                await TrasBuscar();
            }

            return lead;
        }

        public Task<IReadOnlyList<Lead>> ListarAsync(
            EstadoLead? estado,
            Guid? idAsesor,
            Guid? despuesDe,
            int maximo,
            CancellationToken cancelacion
        ) => real.ListarAsync(estado, idAsesor, despuesDe, maximo, cancelacion);

        public void Agregar(Lead lead)
        {
            AlAgregar?.Invoke(lead);
            real.Agregar(lead);
        }

        public Task<bool> GuardarAsync(CancellationToken cancelacion) => real.GuardarAsync(cancelacion);
    }
}
