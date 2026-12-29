using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Features.AceptarAsignacion.V1;
using July.Services.Asignacion.Features.ProcesarAsignacion.V1;
using July.Services.Asignacion.Features.PublicarRegla.V1;
using July.Services.Asignacion.Features.ReactivarLead.V1;
using July.Services.Asignacion.Features.RecibirEvento.V1;
using July.Services.Asignacion.Features.RegistrarColaborador.V1;
using July.Services.Asignacion.Shared.Data;
using July.Services.Asignacion.Shared.Extensions;
using July.Services.Asignacion.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Solicitudes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;
using Cqrs = July.BuildingBlocks.Core.Cqrs;
using Models = July.Services.Asignacion.Models;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Asignacion.IntegrationTests;

/// <summary>MS-12 tal como lo compone <c>AddAsignacion</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class AsignacionIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static readonly string Llave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string? _cadena;

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms12");
        _host = Componer(trabajos: false);
        await _host.Services.MigrarAsync<AsignacionDbContext>(Cancelacion);
        // Las pruebas comparten esquema: cada una parte sin asesores ni leads.
        await EnContextoAsync(async c =>
        {
            await c.Database.ExecuteSqlRawAsync("DELETE FROM MS12.ASIGNACION", Cancelacion);
            return await c.Database.ExecuteSqlRawAsync("DELETE FROM MS12.COLABORADOR", Cancelacion);
        });
        await PublicarReglaAsync("3");
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task La_migracion_queda_aplicada_y_sin_cambios_de_modelo_pendientes()
    {
        await EnContextoAsync(async contexto =>
        {
            (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
            (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
            contexto.Database.HasPendingModelChanges().Should().BeFalse();
            return 0;
        });
    }

    [Fact]
    public async Task El_perfil_va_y_vuelve_con_el_correo_cifrado_y_unico()
    {
        var id = Guid.NewGuid();
        await RegistrarAsync(id, Datos.Correo, "MICRO", "CONSUMO");
        await RegistrarAsync(id, Datos.Correo, "CONSUMO", "VIVIENDA");
        var repetidos = await Task.WhenAll(
            RegistrarAsync(Guid.NewGuid(), "uno@prueba.test", "MICRO"),
            RegistrarAsync(Guid.NewGuid(), "uno@prueba.test", "MICRO")
        );

        repetidos.Where(r => r.Exito).Should().ContainSingle();
        repetidos.Single(r => r.Fallo).Error.Codigo.Should().Be("MS12.CORREO_EN_USO");
        await EnContextoAsync(async contexto =>
        {
            var asesor = await contexto.Asesores.AsNoTracking().SingleAsync(a => a.IdColaborador == id, Cancelacion);
            (asesor.Correo, asesor.Agencia).Should().Be((Datos.Correo, Datos.Agencia));
            asesor.Productos.Should().Equal("CONSUMO", "VIVIENDA");
            var guardado = await contexto
                .Database.SqlQueryRaw<byte[]>(
                    "SELECT CORREO_CIFRADO AS \"Value\" FROM MS12.COLABORADOR WHERE ID_COLABORADOR = {0}",
                    id.ToByteArray()
                )
                .ToListAsync(Cancelacion);
            Encoding.UTF8.GetString(guardado.Single()).Should().NotContain(Datos.Correo);
            return 0;
        });
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IColaboradorRepositorio>();
        (await repositorio.ListarAsync(RolColaborador.Asesor, 10, Cancelacion)).Should().HaveCount(2);
        (await repositorio.DisponiblesAsync("VIVIENDA", Cancelacion)).Should().BeEmpty("no está disponible");
    }

    [Fact]
    public async Task Quince_leads_a_la_vez_desde_dos_replicas_no_pasan_de_la_carga_maxima()
    {
        var asesores = new[] { await AsesorDisponibleAsync(), await AsesorDisponibleAsync() };
        var leads = new List<Guid>();
        for (var i = 0; i < 15; i++)
        {
            leads.Add(await ListoAsync());
        }

        await using var otra = new HostAsincrono(Componer(trabajos: false));
        await Task.WhenAll(leads.Select((lead, i) => ProcesarAsync(lead, i % 2 == 0 ? _host : otra.Host)));
        // Lo que perdió todos sus intentos queda para la siguiente vuelta.
        foreach (var lead in leads)
        {
            await ProcesarAsync(lead, _host);
        }

        await EnContextoAsync(async contexto =>
        {
            var filas = await contexto.Asignaciones.AsNoTracking().ToListAsync(Cancelacion);
            filas
                .Where(f => f.Estado == Models.EstadoAsignacion.Asignado)
                .GroupBy(f => f.IdAsesor!.Value)
                .ToDictionary(g => g.Key, g => g.Count())
                .Should()
                .BeEquivalentTo(asesores.ToDictionary(a => a, _ => 3));
            filas.Count(f => f.Estado == Models.EstadoAsignacion.SinAsesor).Should().Be(9);
            return 0;
        });
        (await EventosAsync(AsesorAsignado.Clave, leads)).Should().Be(6);
    }

    [Fact]
    public async Task Dos_replicas_no_asignan_dos_veces_el_mismo_lead()
    {
        await AsesorDisponibleAsync();
        await AsesorDisponibleAsync();
        var lead = await ListoAsync();
        await using var otra = new HostAsincrono(Componer(trabajos: false));

        var hechos = await Task.WhenAll(ProcesarAsync(lead, _host), ProcesarAsync(lead, otra.Host));

        hechos.Should().ContainSingle(h => h);
        (await EventosAsync(AsesorAsignado.Clave, [lead])).Should().Be(1);
    }

    [Fact]
    public async Task Aceptar_justo_cuando_vence_lo_gana_uno_solo()
    {
        var asesor = await AsesorDisponibleAsync();
        await AsesorDisponibleAsync();
        var lead = await ListoAsync();
        await ProcesarAsync(lead, _host);
        var asignado = await FilaAsync(lead);
        asesor = asignado.IdAsesor!.Value;

        // Una réplica acepta un instante antes del plazo y la otra ya lo ve vencido.
        var antes = new RelojFijo(asignado.VenceEn!.Value.AddTicks(-1));
        var despues = new RelojFijo(asignado.VenceEn.Value);
        var aceptacion = ConAsync(_host, s =>
            ActivatorUtilities
                .CreateInstance<AceptarAsignacionManejador>(s, (TimeProvider)antes)
                .HandleAsync(new(lead, asesor), Cancelacion)
        );
        var vencimiento = ConAsync(_host, s =>
            ActivatorUtilities
                .CreateInstance<ProcesarAsignacionManejador>(s, (TimeProvider)despues)
                .HandleAsync(new(lead), Cancelacion)
        );
        await Task.WhenAll(aceptacion, vencimiento);

        var (aceptada, vencida) = (
            await EventosAsync(AsignacionAceptada.Clave, [lead]),
            await EventosAsync(PlazoAtencionVencido.Clave, [lead])
        );
        (aceptada + vencida).Should().Be(1);
        var fila = await FilaAsync(lead);
        if (aceptada == 1)
        {
            (fila.Estado, fila.IdAsesor).Should().Be((Models.EstadoAsignacion.EnGestion, (Guid?)asesor));
        }
        else
        {
            fila.IdAsesor.Should().NotBe(asesor);
            (await aceptacion).Fallo.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Por_el_broker_el_evento_activa_y_el_trabajo_asigna_una_vez()
    {
        var asesor = await AsesorDisponibleAsync();
        var lead = Guid.NewGuid();
        var sincronizado = Datos.Sincronizado(lead);
        await using var conTrabajo = new HostAsincrono(Componer(trabajos: true));
        await conTrabajo.Host.StartAsync(Cancelacion);
        await EsperarAsync(() => ConsumidorListoAsync("ms12-asignacion.ms11.lead-sincronizado"));
        await EsperarAsync(() => ConsumidorListoAsync("ms12-asignacion.ms10.cita-reservada"));

        await PublicarEventoAsync(new CitaReservada(Guid.NewGuid(), lead, Datos.Agencia, Datos.Ahora));
        await PublicarEventoAsync(sincronizado);
        await PublicarEventoAsync(sincronizado);

        await EsperarAsync(async () => (await BuscarAsync(lead))?.Estado == Models.EstadoAsignacion.Asignado);
        (await FilaAsync(lead)).IdAsesor.Should().Be(asesor);
        (await EventosAsync(AsesorAsignado.Clave, [lead])).Should().Be(1);
    }

    [Fact]
    public async Task Los_pendientes_son_los_que_les_toca_y_la_lista_va_de_lo_mas_nuevo_a_lo_mas_viejo()
    {
        var asesor = await AsesorDisponibleAsync();
        var asignado = await ListoAsync();
        await ProcesarAsync(asignado, _host);
        var sinCita = Guid.NewGuid();
        await RecibirAsync(Datos.Sincronizado(sinCita));
        var listo = await ListoAsync();

        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IAsignacionRepositorio>();
        (await repositorio.PendientesAsync(DateTimeOffset.UtcNow, 10, Cancelacion)).Should().Equal(listo);
        (await repositorio.PendientesAsync(DateTimeOffset.UtcNow.AddDays(2), 10, Cancelacion))
            .Should()
            .BeEquivalentTo([asignado, sinCita, listo]);
        (await repositorio.ListarAsync(null, null, 10, Cancelacion))
            .Select(a => a.IdLead)
            .Should()
            .Equal(listo, sinCita, asignado);
        (await repositorio.ListarAsync(Models.EstadoAsignacion.Asignado, asesor, 10, Cancelacion))
            .Should()
            .ContainSingle();
        (await repositorio.CargasAsync([asesor, Guid.NewGuid()], Cancelacion))
            .Should()
            .Equal(new Dictionary<Guid, int> { [asesor] = 1 });
        (await repositorio.DeLeadsAsync([listo, asignado, Guid.NewGuid()], null, Cancelacion))
            .Select(a => a.IdLead)
            .Should()
            .BeEquivalentTo([listo, asignado]);
        (await repositorio.DeLeadsAsync([listo, asignado], asesor, Cancelacion))
            .Should()
            .ContainSingle()
            .Which.IdLead.Should()
            .Be(asignado);
    }

    [Fact]
    public async Task Dos_replicas_cuentan_un_recordatorio_sin_respuesta_una_vez()
    {
        await AsesorDisponibleAsync();
        var lead = await ListoAsync();
        await ProcesarAsync(lead, _host);
        await using var escucha = new HostAsincrono(Componer(trabajos: false));
        await escucha.Host.StartAsync(Cancelacion);
        await EsperarAsync(() => ConsumidorListoAsync($"ms12-asignacion.{RecordatorioSinRespuesta.Clave}"));
        var evento = new RecordatorioSinRespuesta(
            Guid.NewGuid(),
            lead,
            Datos.Agencia,
            DateTimeOffset.UtcNow.AddDays(1)
        );

        await PublicarEventoAsync(evento);
        await PublicarEventoAsync(evento);
        await EsperarAsync(async () => (await FilaAsync(lead)).ReactivarEn is not null);

        Task<bool> ReactivarAsync() =>
            ConAsync(_host, async s =>
                (
                    await s.GetRequiredService<Cqrs.ICommandHandler<ReactivarLeadComando, bool>>()
                        .HandleAsync(new(lead), Cancelacion)
                ).Valor
            );
        var hechos = await Task.WhenAll(ReactivarAsync(), ReactivarAsync());

        hechos.Should().ContainSingle(h => h);
        var fila = await FilaAsync(lead);
        (fila.Intentos, fila.ReactivarEn).Should().Be((1, null));
        (await EventosAsync(ReactivacionSolicitada.Clave, [lead])).Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task La_atencion_y_la_resolucion_llegan_por_el_broker_y_avisan_al_asesor(bool atencion)
    {
        await AsesorDisponibleAsync();
        var lead = await ListoAsync();
        await ProcesarAsync(lead, _host);
        await using var escucha = new HostAsincrono(Componer(trabajos: false));
        await escucha.Host.StartAsync(Cancelacion);
        IntegrationEvent evento = atencion
            ? new CitaAtendida(Guid.NewGuid(), lead, Datos.Agencia, DateTimeOffset.UtcNow, Guid.NewGuid())
            : new SolicitudResuelta(Guid.NewGuid(), lead, EstadoSolicitud.Aprobada, Guid.NewGuid());
        await EsperarAsync(() => ConsumidorListoAsync($"ms12-asignacion.{evento.ClaveEnrutamiento}"));
        var antes = await EventosAsync("ms13.enviar-aviso", [lead]);

        await PublicarEventoAsync(evento);
        await PublicarEventoAsync(evento);

        await EsperarAsync(async () => await EventosAsync("ms13.enviar-aviso", [lead]) > antes);
        (await EventosAsync("ms13.enviar-aviso", [lead])).Should().Be(antes + 1);
    }

    private static async Task<T> ConAsync<T>(IHost host, Func<IServiceProvider, Task<T>> accion)
    {
        await using var alcance = host.Services.CreateAsyncScope();
        return await accion(alcance.ServiceProvider);
    }

    private static Task<bool> ProcesarAsync(Guid lead, IHost host) =>
        ConAsync(host, async s =>
            (
                await s.GetRequiredService<Cqrs.ICommandHandler<ProcesarAsignacionComando, bool>>()
                    .HandleAsync(new(lead), Cancelacion)
            ).Valor
        );

    private static async Task EsperarAsync(Func<Task<bool>> condicion)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "la condición esperada no se cumplió a tiempo");
            await Task.Delay(200, Cancelacion);
        }
    }

    private IHost Componer(bool trabajos)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms12"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms12-asignacion",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms12-asignacion",
                ["Cifrado:Llaves:1"] = Llave,
                ["Cifrado:LlaveIndice"] = Llave,
            }
        );
        builder.AddAsignacion();
        builder.Services.AddSingleton<ICriteriosPrioridad>(new CriteriosDoble());
        if (trabajos)
        {
            builder.AddAsignacionTrabajos();
        }

        return builder.Build();
    }

    private Task<T> EnContextoAsync<T>(Func<AsignacionDbContext, Task<T>> accion) =>
        ConAsync(_host, s => accion(s.GetRequiredService<AsignacionDbContext>()));

    private Task<Models.Asignacion?> BuscarAsync(Guid lead) =>
        EnContextoAsync(c => c.Asignaciones.AsNoTracking().SingleOrDefaultAsync(a => a.IdLead == lead, Cancelacion));

    private async Task<Models.Asignacion> FilaAsync(Guid lead) => (await BuscarAsync(lead))!;

    private Task<int> RecibirAsync(IntegrationEvent evento) => ConAsync(_host, async s =>
        {
            await s.GetRequiredService<Cqrs.ICommandHandler<RecibirEventoComando, bool>>()
                .HandleAsync(new(evento), Cancelacion);
            return await s.GetRequiredService<AsignacionDbContext>().SaveChangesAsync(Cancelacion);
        });

    private async Task<Guid> ListoAsync()
    {
        var lead = Guid.NewGuid();
        await RecibirAsync(new CitaReservada(Guid.NewGuid(), lead, Datos.Agencia, Datos.Ahora));
        await RecibirAsync(Datos.Sincronizado(lead));
        return lead;
    }

    private Task<July.BuildingBlocks.Core.Results.Result<Dtos.V1.ColaboradorDto>> RegistrarAsync(
        Guid id,
        string correo,
        params string[] lineas
    ) =>
        ConAsync(_host, s =>
            s.GetRequiredService<Cqrs.ICommandHandler<RegistrarColaboradorComando, Dtos.V1.ColaboradorDto>>()
                .HandleAsync(
                    new(id, new(Datos.Nombre, RolColaborador.Asesor, Datos.Agencia, correo, lineas)),
                    Cancelacion
                )
        );

    private async Task<Guid> AsesorDisponibleAsync()
    {
        var id = Guid.NewGuid();
        (await RegistrarAsync(id, $"{id:N}@prueba.test", Datos.Linea)).Exito.Should().BeTrue();
        await ConAsync(_host, async s =>
        {
            var colaboradores = s.GetRequiredService<IColaboradorRepositorio>();
            var asesor = (Models.AsesorComercial)(await colaboradores.ObtenerAsync(id, Cancelacion))!;
            asesor.MarcarDisponibilidad(true);
            return await colaboradores.GuardarAsync(Cancelacion);
        });
        return id;
    }

    private Task<July.BuildingBlocks.Core.Results.Result<Dtos.V1.ReglaDto>> PublicarReglaAsync(string carga) =>
        ConAsync(_host, s =>
            s.GetRequiredService<Cqrs.ICommandHandler<PublicarReglaComando, Dtos.V1.ReglaDto>>()
                .HandleAsync(new(new(Guid.NewGuid(), Datos.Parametros(carga)), Datos.Jefe), Cancelacion)
        );

    private Task<int> EventosAsync(string clave, IReadOnlyCollection<Guid> leads) =>
        EnContextoAsync(async c =>
        {
            var contenidos = await c
                .Outbox.Where(m => m.ClaveEnrutamiento == clave)
                .Select(m => m.Contenido)
                .ToListAsync(Cancelacion);
            return contenidos.Count(t => leads.Any(l => t.Contains(l.ToString(), StringComparison.Ordinal)));
        });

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

    private async Task<bool> ConsumidorListoAsync(string cola)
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

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    /// <summary>Otra réplica: se detiene y se libera al terminar la prueba.</summary>
    private sealed class HostAsincrono(IHost host) : IAsyncDisposable
    {
        public IHost Host => host;

        public async ValueTask DisposeAsync()
        {
            await host.StopAsync();
            host.Dispose();
        }
    }
}
