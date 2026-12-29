using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Precalificacion;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Features.ConfirmarSolicitud.V1;
using July.Services.Solicitudes.Features.RegistrarDatos.V1;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.Shared.Clients;
using July.Services.Solicitudes.Shared.Data;
using July.Services.Solicitudes.Shared.Extensions;
using July.Services.Solicitudes.TestShared;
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

namespace July.Services.Solicitudes.IntegrationTests;

/// <summary>MS-06 tal como lo compone <c>AddSolicitud</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class SolicitudIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static string? _cadena;

    private readonly ProspectosFalso _prospectos = new();
    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms06");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms06"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms06-solicitud",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms06-solicitud",
            }
        );
        builder.AddSolicitud();
        _host = builder.Build();
        await _host.Services.MigrarAsync<SolicitudDbContext>(Cancelacion);
        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^ms06-solicitud\\.",
            "{\"dead-letter-exchange\":\"july.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.QueueDeclareAsync("prueba.confirmada", durable: true, exclusive: false, autoDelete: false);
            await canal.QueueBindAsync("prueba.confirmada", "july.eventos", "ms06.solicitud-confirmada");
            // Antes de publicar: la cola del consumidor de MS-06 y la de mensajes fallidos.
            await canal.ExchangeDeclareAsync("july.fallidos", ExchangeType.Fanout, durable: true);
            await canal.QueueDeclareAsync("fallidos", durable: true, exclusive: false, autoDelete: false);
            await canal.QueueBindAsync("fallidos", "july.fallidos", string.Empty);
        });
        await _host.StartAsync(Cancelacion);
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (!await ConsumidorListoAsync())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "el consumidor debía suscribirse");
            await Task.Delay(100, Cancelacion);
        }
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
        var contexto = alcance.ServiceProvider.GetRequiredService<SolicitudDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public void AddSolicitud_registra_los_clientes_de_MS04_MS07_y_MS08()
    {
        using var alcance = _host.Services.CreateScope();

        alcance.ServiceProvider.GetRequiredService<IProspectos>().Should().BeOfType<ProspectosHttp>();
        alcance.ServiceProvider.GetRequiredService<ICatalogoLineas>().Should().BeOfType<CatalogoLineasHttp>();
        alcance.ServiceProvider.GetRequiredService<ISimulaciones>().Should().BeOfType<SimulacionesHttp>();
    }

    [Fact]
    public async Task Todas_las_columnas_van_y_vuelven()
    {
        var solicitud = await Datos.CompletaAsync();
        var sinFin = new string('ñ', SolicitudCredito.LargoDestino);
        await solicitud.RegistrarDatoAsync(CampoSolicitud.Destino, sinFin, Vale);
        await solicitud.RegistrarDatoAsync(
            CampoSolicitud.ActividadEconomica,
            new string('é', SolicitudCredito.LargoActividad),
            Vale
        );
        await solicitud.RegistrarDatoAsync(CampoSolicitud.Monto, "999999999999,99", Vale);
        await solicitud.RegistrarDatoAsync(CampoSolicitud.Plazo, "32767", Vale);
        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        solicitud.Elegir(Guid.NewGuid(), DateTimeOffset.UtcNow);
        await CrearAsync(solicitud);

        var leida = await ConRepositorioAsync(r => r.ObtenerAsync(solicitud.IdSolicitud, Cancelacion));
        var porLead = await ConRepositorioAsync(r => r.BuscarPorLeadAsync(solicitud.IdLead, Cancelacion));

        leida.Should().BeEquivalentTo(solicitud);
        porLead!.IdSolicitud.Should().Be(solicitud.IdSolicitud);
        (await ConRepositorioAsync(r => r.ObtenerAsync(Guid.NewGuid(), Cancelacion))).Should().BeNull();
        (await ConRepositorioAsync(r => r.BuscarPorLeadAsync(Guid.NewGuid(), Cancelacion))).Should().BeNull();
    }

    [Fact]
    public async Task Un_lead_una_solicitud_y_el_choque_deja_el_contexto_limpio()
    {
        var primera = Datos.Solicitud();
        await CrearAsync(primera);
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>();
        var contexto = alcance.ServiceProvider.GetRequiredService<SolicitudDbContext>();
        repositorio.Agregar(Datos.Solicitud(lead: primera.IdLead));

        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();

        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Theory]
    [InlineData("MONTO = 0", "CK_SOLICITUD_MONTO")]
    [InlineData("PLAZO = 0", "CK_SOLICITUD_PLAZO")]
    [InlineData("INGRESOS_MENSUALES = -1", "CK_SOLICITUD_INGRESOS_VALOR")]
    [InlineData("INGRESOS_ORIGEN = NULL", "CK_SOLICITUD_INGRESOS")]
    [InlineData("ACTIVIDAD_ORIGEN = NULL", "CK_SOLICITUD_ACTIVIDAD")]
    [InlineData("ESTADO = 'OTRO'", "CK_SOLICITUD_ESTADO")]
    [InlineData("ESTADO = 'CONFIRMADA', MONTO = NULL", "CK_SOLICITUD_COMPLETA")]
    public async Task Las_restricciones_de_DAT_02_se_aplican(string cambio, string restriccion)
    {
        var solicitud = await Datos.CompletaAsync();
        await CrearAsync(solicitud);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<SolicitudDbContext>();

        var sql = $"UPDATE MS06.SOLICITUD_CREDITO SET {cambio} WHERE ID_SOLICITUD = {{0}}";

        var actualizar = () =>
            contexto.Database.ExecuteSqlRawAsync(sql, [solicitud.IdSolicitud.ToByteArray()], Cancelacion);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    /// <summary>Las dos leen EN_CAPTURA antes de que ninguna guarde: ESTADO es token de concurrencia.</summary>
    [Fact]
    public async Task Dos_confirmaciones_simultaneas_publican_un_solo_evento()
    {
        var solicitud = await Datos.CompletaAsync();
        await CrearAsync(solicitud);
        var ambas = new Barrera();

        var resultados = await Task.WhenAll(
            ConfirmarAsync(solicitud.IdSolicitud, ambas),
            ConfirmarAsync(solicitud.IdSolicitud, ambas)
        );

        resultados.Select(r => r.Estado).Should().AllBeEquivalentTo(EstadoSolicitud.Confirmada);
        var recibidos = new List<JsonElement>();
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (recibidos.Count == 0 && DateTime.UtcNow < limite)
        {
            await Task.Delay(500, Cancelacion);
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync("prueba.confirmada", autoAck: true) is { } mensaje)
                {
                    var evento = JsonElement.Parse(mensaje.Body.Span);
                    if (evento.GetProperty("idSolicitud").GetGuid() == solicitud.IdSolicitud)
                    {
                        recibidos.Add(evento);
                    }
                }
            });
        }

        recibidos.Should().ContainSingle();
        recibidos[0].GetProperty("linea").GetString().Should().Be("MICRO");
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<SolicitudDbContext>();
        var id = solicitud.IdSolicitud.ToString();
        var outbox = await contexto.Outbox.AsNoTracking().ToListAsync(Cancelacion);
        outbox.Count(m => m.Contenido.Contains(id, StringComparison.OrdinalIgnoreCase)).Should().Be(1);
    }

    /// <summary>
    /// Una confirmación no pisa un cambio de línea que borró el monto: los datos también son tokens de
    /// concurrencia.
    /// </summary>
    [Theory]
    [InlineData("Monto")]
    [InlineData("Plazo")]
    [InlineData("Destino")]
    [InlineData("IngresosMensuales")]
    [InlineData("ActividadEconomica")]
    [InlineData("LineaCodigo")]
    [InlineData("Estado")]
    [InlineData("IdSimulacionElegida")]
    [InlineData("PrecalificadoEn")]
    public async Task Nadie_escribe_sobre_lo_que_no_leyo(string propiedad)
    {
        var solicitud = await Datos.CompletaAsync();
        await CrearAsync(solicitud);
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>();
        var leida = await repositorio.ObtenerAsync(solicitud.IdSolicitud, Cancelacion);
        await using (var otro = _host.Services.CreateAsyncScope())
        {
            var contexto = otro.ServiceProvider.GetRequiredService<SolicitudDbContext>();
            var fila = await contexto.Solicitudes.SingleAsync(s => s.IdSolicitud == solicitud.IdSolicitud, Cancelacion);
            contexto.Entry(fila).Property(propiedad).CurrentValue = propiedad switch
            {
                "Monto" or "IngresosMensuales" => 7000m,
                "Plazo" => 12,
                "IdSimulacionElegida" => Guid.NewGuid(),
                "PrecalificadoEn" => DateTimeOffset.UtcNow,
                "Estado" => EstadoSolicitud.Confirmada,
                _ => "OTRO",
            };
            await contexto.SaveChangesAsync(Cancelacion);
        }

        leida!.CambiarLinea("VIVIENDA", montoVale: false, plazoVale: false);

        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();
    }

    [Fact]
    public async Task Registrar_datos_guarda_contra_Oracle()
    {
        var solicitud = Datos.Solicitud();
        await CrearAsync(solicitud);
        await using var alcance = _host.Services.CreateAsyncScope();
        var manejador = new RegistrarDatosManejador(
            alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>(),
            _prospectos,
            new CatalogoFalso()
        );

        var registro = await manejador.HandleAsync(
            new(solicitud.IdSolicitud, [new("MONTO", "600"), new("PLAZO", "12"), new("DESTINO", "Capital")]),
            Cancelacion
        );

        registro.Valor.CampoPendiente.Should().Be(CampoSolicitud.IngresosMensuales);
        var leida = await ConRepositorioAsync(r => r.ObtenerAsync(solicitud.IdSolicitud, Cancelacion));
        (leida!.Monto, leida.Plazo, leida.Destino).Should().Be((600m, 12, "Capital"));
    }

    [Fact]
    public async Task PrecalificacionEmitida_se_guarda_una_vez_con_sus_factores_y_la_anterior_no_la_pisa()
    {
        var (solicitud, simulacion) = await ElegidaAsync();
        var ahora = DateTimeOffset.UtcNow;
        var primera = Emitida(solicitud, simulacion, ahora, ["uno", "dos", "tres"], "REV-0123456789");
        var segunda = Emitida(solicitud, simulacion, ahora.AddSeconds(1), ["cuatro", "cinco"], null);

        await PublicarAsync(primera);
        await PublicarAsync(segunda);
        await PublicarAsync(segunda);
        var tardia = Emitida(solicitud, simulacion, ahora.AddSeconds(-5), ["vieja"], null);
        await PublicarAsync(tardia);
        // Llega la última por la misma cola: cuando está en el inbox, las demás ya se consumieron.
        await EsperarInboxAsync(tardia.Id);

        var leida = await ConRepositorioAsync(r => r.ObtenerAsync(solicitud.IdSolicitud, Cancelacion));
        leida!.Factores.Should().Equal("cuatro", "cinco");
        leida.PrecalificadoEn.Should().Be(segunda.OcurridoEn);
        (leida.Resultado, leida.CapacidadPago, leida.VersionReglas, leida.NumeroCasoRevision)
            .Should()
            .Be((ResultadoPrecalificacion.ARevisar, 210.55m, "v1", null));
        leida.ResultadoCondicionado.Should().BeTrue();

        // Otro escenario borra el resultado y sus filas.
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>();
        var guardada = await repositorio.ObtenerAsync(solicitud.IdSolicitud, Cancelacion);
        guardada!.Elegir(Guid.NewGuid(), DateTimeOffset.UtcNow);
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeTrue();
        var borrada = await ConRepositorioAsync(r => r.ObtenerAsync(solicitud.IdSolicitud, Cancelacion));
        borrada!.Resultado.Should().BeNull();
        borrada.Factores.Should().BeEmpty();
    }

    [Fact]
    public async Task Los_documentos_y_la_resolucion_van_y_vuelven_de_Oracle()
    {
        var solicitud = await Datos.PrecalificadaAsync();
        await CrearAsync(solicitud);
        var colaborador = Guid.NewGuid();
        var cuando = DateTimeOffset.UtcNow;

        await CambiarAsync(s => s.RegistrarDocumento("Cédula", colaborador, cuando));
        await CambiarAsync(s => s.RegistrarDocumento("Rol de pagos", colaborador, cuando.AddSeconds(1)));
        await CambiarAsync(s => s.ActualizarEstado(EstadoSolicitud.EnResolucion));
        await CambiarAsync(s => s.ActualizarEstado(EstadoSolicitud.Negada));

        var leida = await ConRepositorioAsync(r => r.ObtenerAsync(solicitud.IdSolicitud, Cancelacion));
        (leida!.Estado, leida.Resultado).Should().Be((EstadoSolicitud.Negada, ResultadoPrecalificacion.Apto));
        leida.Documentos.Should().Equal("Cédula", "Rol de pagos");

        async Task CambiarAsync(Action<SolicitudCredito> cambiar)
        {
            await using var alcance = _host.Services.CreateAsyncScope();
            var repositorio = alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>();
            cambiar((await repositorio.ObtenerAsync(solicitud.IdSolicitud, Cancelacion))!);
            (await repositorio.GuardarAsync(Cancelacion)).Should().BeTrue();
        }
    }

    [Fact]
    public async Task La_bandeja_por_estado_y_por_asesor_sale_de_Oracle()
    {
        var solicitud = await Datos.PrecalificadaAsync();
        solicitud.ActualizarEstado(EstadoSolicitud.EnResolucion);
        await CrearAsync(solicitud);
        var asesor = Guid.NewGuid();
        await using (var alcance = _host.Services.CreateAsyncScope())
        {
            var escribe = alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>();
            escribe.Agregar(Models.AsesorLead.Nuevo(solicitud.IdLead, asesor, DateTimeOffset.UtcNow));
            (await escribe.GuardarAsync(Cancelacion)).Should().BeTrue();
        }

        var enCola = await ConRepositorioAsync(r => r.PorEstadoAsync([EstadoSolicitud.EnResolucion], 100, Cancelacion));
        var suyas = await ConRepositorioAsync(r => r.DeAsesorAsync(asesor, null, 100, Cancelacion));

        enCola.Should().Contain(s => s.IdSolicitud == solicitud.IdSolicitud);
        suyas.Should().ContainSingle().Which.CapacidadPago.Should().Be(210m);
        (await ConRepositorioAsync(r => r.DeAsesorAsync(asesor, EstadoSolicitud.Negada, 100, Cancelacion)))
            .Should()
            .BeEmpty();
    }

    [Fact]
    public async Task El_asesor_que_asigna_MS12_llega_por_el_broker()
    {
        var (lead, asesor) = (Guid.NewGuid(), Guid.NewGuid());
        var evento = new AsesorAsignado(lead, asesor, Guid.NewGuid(), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (!await ConsumidorListoAsync($"ms06-solicitud.{AsesorAsignado.Clave}"))
        {
            DateTime.UtcNow.Should().BeBefore(limite, "el consumidor debía suscribirse");
            await Task.Delay(100, Cancelacion);
        }

        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                AsesorAsignado.Clave,
                mandatory: true,
                new BasicProperties { MessageId = evento.Id.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(evento, Web),
                Cancelacion
            )
        );
        await EsperarInboxAsync(evento.Id);

        var leido = await ConRepositorioAsync(r => r.AsesorDeAsync(lead, Cancelacion));
        leido!.IdAsesor.Should().Be(asesor);
    }

    [Fact]
    public async Task PrecalificacionEmitida_de_una_solicitud_desconocida_va_a_fallidos()
    {
        var evento = Emitida(Datos.Solicitud(), Guid.NewGuid(), DateTimeOffset.UtcNow, [], null);

        await PublicarAsync(evento);

        string? fallido = null;
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (fallido != evento.Id.ToString())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "el mensaje debía llegar a fallidos");
            await Task.Delay(100, Cancelacion);
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("fallidos", autoAck: true))?.BasicProperties.MessageId
            );
        }
    }

    [Theory]
    [InlineData("RESULTADO = 'OTRO'", "CK_SOLICITUD_RESULTADO")]
    [InlineData("CAPACIDAD_PAGO = -1", "CK_SOLICITUD_CAPACIDAD")]
    [InlineData("RESULTADO = 'APTO'", "CK_SOLICITUD_PRECALIFICACION")]
    [InlineData("ESTADO = 'EN_RESOLUCION'", "CK_SOLICITUD_RESOLUCION")]
    public async Task Las_restricciones_de_la_precalificacion_se_aplican(string cambio, string restriccion)
    {
        var (solicitud, _) = await ElegidaAsync();
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<SolicitudDbContext>();
        var sql = $"UPDATE MS06.SOLICITUD_CREDITO SET {cambio} WHERE ID_SOLICITUD = {{0}}";

        var actualizar = () =>
            contexto.Database.ExecuteSqlRawAsync(sql, [solicitud.IdSolicitud.ToByteArray()], Cancelacion);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    private static Task<string?> Vale(decimal? monto, int? plazo) => Task.FromResult<string?>(null);

    private static PrecalificacionEmitida Emitida(
        SolicitudCredito s,
        Guid simulacion,
        DateTimeOffset cuando,
        string[] factores,
        string? caso
    ) =>
        new(s.IdLead, s.IdSolicitud, ResultadoPrecalificacion.ARevisar, "v1")
        {
            OcurridoEn = cuando,
            IdSimulacion = simulacion,
            IdRegla = Guid.NewGuid(),
            CapacidadPago = 210.55m,
            ResultadoCondicionado = true,
            Factores = factores,
            NumeroCasoRevision = caso,
        };

    private Task PublicarAsync(PrecalificacionEmitida evento) =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                PrecalificacionEmitida.Clave,
                mandatory: true,
                new BasicProperties { MessageId = evento.Id.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(evento, Web),
                Cancelacion
            )
        );

    private async Task EsperarInboxAsync(Guid id)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            await using var alcance = _host.Services.CreateAsyncScope();
            var contexto = alcance.ServiceProvider.GetRequiredService<SolicitudDbContext>();
            if (await contexto.Inbox.AnyAsync(m => m.EventoId == id, Cancelacion))
            {
                return;
            }

            DateTime.UtcNow.Should().BeBefore(limite, "el evento debía consumirse");
            await Task.Delay(100, Cancelacion);
        }
    }

    private async Task<(SolicitudCredito Solicitud, Guid Simulacion)> ElegidaAsync()
    {
        var solicitud = await Datos.CompletaAsync();
        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        var simulacion = Guid.NewGuid();
        solicitud.Elegir(simulacion, DateTimeOffset.UtcNow);
        await CrearAsync(solicitud);
        return (solicitud, simulacion);
    }

    private async Task<bool> ConsumidorListoAsync(string cola = "ms06-solicitud.ms09.precalificacion-emitida")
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

    private async Task CrearAsync(SolicitudCredito solicitud)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>();
        repositorio.Agregar(solicitud);
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeTrue();
    }

    private async Task<SolicitudDto> ConfirmarAsync(Guid id, Barrera barrera)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var manejador = new ConfirmarSolicitudManejador(
            servicios.GetRequiredService<ISolicitudRepositorio>(),
            barrera,
            servicios.GetRequiredService<IEventPublisher>()
        );
        return (await manejador.HandleAsync(new(id), Cancelacion)).Valor;
    }

    private async Task<T> ConRepositorioAsync<T>(Func<ISolicitudRepositorio, Task<T>> accion)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await accion(alcance.ServiceProvider.GetRequiredService<ISolicitudRepositorio>());
    }

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    /// <summary>MS-04 que no responde hasta que las dos confirmaciones hayan leído la solicitud.</summary>
    private sealed class Barrera : IProspectos
    {
        private readonly TaskCompletionSource _ambas = new();
        private int _llegadas;

        public async Task<IdentidadProspecto> IdentidadAsync(Guid idProspecto, CancellationToken cancelacion)
        {
            if (Interlocked.Increment(ref _llegadas) == 2)
            {
                _ambas.SetResult();
            }

            await _ambas.Task.WaitAsync(cancelacion);
            return Datos.Identidad;
        }
    }
}
