using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle.Outbox;
using July.Panel.Bff.Features.TiempoReal;
using July.Panel.Bff.Shared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Solicitudes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Seguridad;
using static July.Services.Shared.Enumeraciones.RolColaborador;

namespace July.Panel.Bff.EndToEndTests;

/// <summary>Clientes reales de SignalR; lo que haría el consumidor del broker se llama a mano.</summary>
public sealed class TiempoRealTests : IAsyncLifetime
{
    private const string Fin = "fin";

    private static readonly Guid AsesorA = Guid.NewGuid();
    private static readonly Guid AsesorB = Guid.NewGuid();
    private static readonly Guid Lead = Guid.NewGuid();
    private static readonly DateTimeOffset Cuando = DateTimeOffset.UtcNow;

    private readonly Dictionary<string, (Guid Id, Channel<Cambio> Buzon)> _clientes = [];
    private readonly List<HubConnection> _conexiones = [];
    private PanelEnMemoria _panel = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _panel = await PanelEnMemoria.IniciarAsync();
        await ConectarAsync("jefe", JefeComercial);
        await ConectarAsync("asesorA", Asesor, AsesorA);
        await ConectarAsync("asesorB", Asesor, AsesorB);
        await ConectarAsync("comite", ComiteCredito);
        await ConectarAsync("loja", Agencia, agencia: "LOJA");
        await ConectarAsync("otraAgencia", Agencia, agencia: "OTRA");
        await ConectarAsync("marketing", Marketing);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var conexion in _conexiones)
        {
            await conexion.DisposeAsync();
        }

        await _panel.DisposeAsync();
    }

    [Fact]
    public async Task El_asesor_solo_recibe_lo_de_sus_leads()
    {
        // Antes de saber de quién es el lead, ningún asesor se entera.
        await ComprobarAsync(new CitaAtendida(Guid.NewGuid(), Lead, "LOJA", Cuando, Guid.NewGuid()), "loja");
        await ComprobarAsync(new AsesorAsignado(Lead, AsesorA, Guid.NewGuid(), Cuando, Cuando), "jefe", "asesorA");
        await ComprobarAsync(new AsignacionAceptada(Lead, Guid.NewGuid(), AsesorA), "jefe", "asesorA");
        await ComprobarAsync(new PlazoAtencionVencido(Lead, AsesorA, Cuando), "jefe", "asesorA");
        await ComprobarAsync(new PrioridadCalculada(Lead, Prioridad.Caliente, Guid.NewGuid()), "jefe", "asesorA");
        await ComprobarAsync(new CitaReservada(Guid.NewGuid(), Lead, "LOJA", Cuando), "loja", "asesorA");
        await ComprobarAsync(new CitaReprogramada(Guid.NewGuid(), Lead, "OTRA", Cuando), "otraAgencia", "asesorA");
        await ComprobarAsync(new CitaConfirmada(Guid.NewGuid(), Lead, "LOJA", Cuando), "loja", "asesorA");
        await ComprobarAsync(new SolicitudEnResolucion(Guid.NewGuid(), Lead, AsesorA), "comite", "asesorA");
        await ComprobarAsync(
            new SolicitudResuelta(Guid.NewGuid(), Lead, EstadoSolicitud.Aprobada, Guid.NewGuid()),
            "comite",
            "asesorA"
        );
        await ComprobarAsync(
            new LeadCerrado(Lead, Guid.NewGuid(), Guid.NewGuid(), AsesorA, EstadoLead.Perdido),
            "jefe",
            "asesorA"
        );

        // Cerrado: ya no se le sigue.
        await ComprobarAsync(new CitaAtendida(Guid.NewGuid(), Lead, "LOJA", Cuando, Guid.NewGuid()), "loja");
    }

    [Fact]
    public async Task Los_avisos_y_derivaciones_van_a_su_destinatario()
    {
        await ComprobarAsync(
            new ConversacionDerivada(Guid.NewGuid(), Guid.NewGuid(), TipoCanal.Web),
            "asesorA",
            "asesorB"
        );
        await ComprobarAsync(new EnviarAviso { IdColaboradorDestino = AsesorB, Contenido = "x" }, "asesorB");
        await ComprobarAsync(new EnviarAviso { RolDestino = Marketing, Contenido = "x" }, "marketing");
        await ComprobarAsync(new EnviarAviso { RolDestino = Agencia, Contenido = "x" }, "loja", "otraAgencia");
        await ComprobarAsync(
            new EnviarAviso
            {
                RolDestino = Agencia,
                Agencia = "LOJA",
                Contenido = "x",
            },
            "loja"
        );
    }

    [Fact]
    public async Task Quien_esta_en_varios_grupos_recibe_cada_cambio_una_sola_vez()
    {
        var (comite, jefe) = (Guid.NewGuid(), Guid.NewGuid());
        await ConectarAsync("comiteAsesor", ComiteCredito, comite, tambien: Asesor);
        await ConectarAsync("jefeAsesor", JefeComercial, jefe, tambien: Asesor);

        // El asesor del comité la envía: le toca por su rol y por ser quien la envió.
        await ComprobarAsync(new SolicitudEnResolucion(Guid.NewGuid(), Lead, comite), "comite", "comiteAsesor");
        await ComprobarAsync(new AsesorAsignado(Lead, jefe, Guid.NewGuid(), Cuando, Cuando), "jefe", "jefeAsesor");
    }

    [Fact]
    public async Task El_mensaje_lleva_tipo_e_identificadores_y_nada_mas()
    {
        var cita = new CitaReservada(Guid.NewGuid(), Lead, "LOJA", Cuando);

        await RepartirAsync(cita);
        var recibido = await _clientes["loja"].Buzon.Reader.ReadAsync(Cancelacion);

        recibido.Should().Be(new Cambio("cita-reservada", Lead, cita.IdCita));
        JsonSerializer
            .Serialize(new Cambio("aviso", null, cita.Id), JsonSerializerOptions.Web)
            .Should()
            .Be($$"""{"tipo":"aviso","id":"{{cita.Id}}"}""");
    }

    [Fact]
    public void El_consumidor_se_suscribe_a_los_eventos_que_sabe_repartir() =>
        Reparto
            .Claves.Should()
            .OnlyHaveUniqueItems()
            .And.HaveCount(17)
            .And.Contain(["ms10.cita-atendida", "ms06.solicitud-en-resolucion", "ms06.solicitud-resuelta"])
            .And.Contain("ms05.lead-cerrado");

    [Fact]
    public async Task El_token_en_la_consulta_no_llega_a_los_registros_y_sin_el_no_se_conecta()
    {
        var token = PanelEnMemoria.Token(Marketing);

        await using var conexion = Construir($"?access_token={token}");
        await conexion.StartAsync(Cancelacion);
        var sinToken = () => Construir(string.Empty).StartAsync(Cancelacion);
        _panel.Api.Autenticar(null);
        var otraRuta = await _panel.Api.Cliente.GetAsync($"/v1/panel/avisos?access_token={token}", Cancelacion);

        await sinToken.Should().ThrowAsync<Exception>();
        otraRuta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _panel.Registros.Lineas.Should().NotBeEmpty().And.NotContain(l => l.Contains(token.Split('.')[2]));
    }

    [Fact]
    public async Task Con_el_broker_caido_el_panel_sigue_respondiendo()
    {
        await using var api = await ApiEnMemoria.IniciarAsync(
            PanelEnMemoria.Audiencia,
            builder =>
            {
                builder.Configuration["ConnectionStrings:rabbitmq"] = "amqp://guest:guest@127.0.0.1:1";
                builder.Configuration["RabbitMq:Servicio"] = PanelEnMemoria.Audiencia;
                builder.Configuration["RabbitMq:EsperaReconexion"] = "00:00:00.100";
                builder.AddServiceDefaults();
                builder.AddPanel();
                builder.AddPanelEventos();
            },
            app =>
            {
                app.MapPanelEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        await Task.Delay(TimeSpan.FromMilliseconds(500), Cancelacion);

        (await api.Cliente.GetAsync("/health", Cancelacion)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // La marca es un aviso personal cuyo id es el del colaborador, para reconocerla.
    private static EnviarAviso Marca(Guid colaborador) =>
        new()
        {
            Id = colaborador,
            IdColaboradorDestino = colaborador,
            Contenido = Fin,
        };

    private static async Task<List<Cambio>> HastaLaMarcaDeAsync(
        ChannelReader<Cambio> buzon,
        Guid marca,
        CancellationToken limite
    )
    {
        List<Cambio> recibidos = [];
        for (var cambio = await buzon.ReadAsync(limite); cambio.Id != marca; cambio = await buzon.ReadAsync(limite))
        {
            recibidos.Add(cambio);
        }

        return recibidos;
    }

    private HubConnection Construir(string consulta) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(_panel.Api.Cliente.BaseAddress!, PanelExtensions.RutaTiempoReal + consulta), o =>
            {
                o.Transports = HttpTransportType.WebSockets;
                o.SkipNegotiation = true;
            })
            .Build();

    private async Task ConectarAsync(
        string nombre,
        RolColaborador rol,
        Guid? sujeto = null,
        string? agencia = null,
        RolColaborador? tambien = null
    )
    {
        var id = sujeto ?? Guid.NewGuid();
        var buzon = Channel.CreateUnbounded<Cambio>();
        var conexion = Construir(
            $"?access_token={TokensPrueba.Para(rol, PanelEnMemoria.Audiencia, agencia, id.ToString(), tambien)}"
        );
        conexion.On<Cambio>(Reparto.Metodo, c => buzon.Writer.TryWrite(c));
        await conexion.StartAsync(Cancelacion);
        _conexiones.Add(conexion);
        _clientes[nombre] = (id, buzon);

        // StartAsync vuelve antes de que el servidor termine de meterla en sus grupos: se espera el primer aviso.
        for (var intento = 0; intento < 50; intento++)
        {
            await RepartirAsync(Marca(id));
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
            limite.CancelAfter(TimeSpan.FromMilliseconds(100));
            try
            {
                await HastaLaMarcaDeAsync(buzon.Reader, id, limite.Token);
                return;
            }
            catch (OperationCanceledException) when (!Cancelacion.IsCancellationRequested)
            {
                // Aún no estaba en el grupo.
            }
        }

        throw new TimeoutException($"{nombre} no entró en sus grupos.");
    }

    private Task RepartirAsync(IntegrationEvent evento) =>
        _panel
            .Api.App.Services.GetRequiredService<Reparto>()
            .RepartirAsync(
                evento.ClaveEnrutamiento,
                System.Text.Encoding.UTF8.GetBytes(OutboxMessage.De(evento).Contenido),
                Cancelacion
            );

    /// <summary>Lo reciben esos y nadie más: una marca posterior cierra lo que cada uno alcanzó a recibir.</summary>
    private async Task ComprobarAsync(IntegrationEvent evento, params string[] destinatarios)
    {
        await RepartirAsync(evento);
        foreach (var (nombre, (id, buzon)) in _clientes)
        {
            await RepartirAsync(Marca(id));
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
            limite.CancelAfter(TimeSpan.FromSeconds(10));
            var recibidos = await HastaLaMarcaDeAsync(buzon.Reader, id, limite.Token);
            recibidos
                .Should()
                .HaveCount(destinatarios.Contains(nombre) ? 1 : 0, $"{nombre} con {evento.ClaveEnrutamiento}");
        }
    }
}
