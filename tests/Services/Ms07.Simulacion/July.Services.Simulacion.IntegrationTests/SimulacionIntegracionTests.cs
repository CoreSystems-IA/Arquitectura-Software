using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Features.CalcularSimulacion.V1;
using July.Services.Simulaciones.Shared.Clients;
using July.Services.Simulaciones.Shared.Data;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Simulaciones.TestShared;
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

namespace July.Services.Simulaciones.IntegrationTests;

/// <summary>MS-07 tal como lo compone <c>AddSimulacion</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class SimulacionIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static string? _cadena;

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms07");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms07"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms07-simulacion",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms07-simulacion",
            }
        );
        builder.AddSimulacion();
        _host = builder.Build();
        await _host.Services.MigrarAsync<SimulacionDbContext>(Cancelacion);
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.QueueDeclareAsync("prueba.calculada", durable: true, exclusive: false, autoDelete: false);
            await canal.QueueBindAsync("prueba.calculada", "july.eventos", "ms07.simulacion-calculada");
        });
        await _host.StartAsync(Cancelacion);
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
        var contexto = alcance.ServiceProvider.GetRequiredService<SimulacionDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
        alcance.ServiceProvider.GetRequiredService<ICatalogoLineas>().Should().BeOfType<CatalogoLineasHttp>();
    }

    [Fact]
    public async Task Todas_las_columnas_van_y_vuelven_por_solicitud_y_en_orden()
    {
        var solicitud = Guid.NewGuid();
        var primera = Datos.Simulacion(solicitud: solicitud);
        var segunda = Datos.Simulacion(19999.99m, 36, solicitud: solicitud);
        await CrearAsync(primera);
        await CrearAsync(segunda);
        await CrearAsync(Datos.Simulacion());

        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISimulacionRepositorio>();

        (await repositorio.DeSolicitudAsync(solicitud, Cancelacion))
            .Should()
            .BeEquivalentTo([primera, segunda], o => o.WithStrictOrdering());
        (await repositorio.ObtenerAsync(Guid.NewGuid(), Cancelacion)).Should().BeNull();
    }

    [Fact]
    public async Task Repetir_el_identificador_choca_y_deja_el_contexto_limpio()
    {
        var primera = Datos.Simulacion();
        await CrearAsync(primera);
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISimulacionRepositorio>();
        var contexto = alcance.ServiceProvider.GetRequiredService<SimulacionDbContext>();
        repositorio.Agregar(Datos.Simulacion(id: primera.IdSimulacion));

        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();

        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Theory]
    [InlineData("ORIGEN = 'OTRO'", "CK_SIMULACION_ORIGEN")]
    [InlineData("MONTO = 0", "CK_SIMULACION_")]
    [InlineData("PLAZO = 0", "CK_SIMULACION_PLAZO")]
    [InlineData("TASA = 1", "CK_SIMULACION_TASA")]
    [InlineData("CUOTA_MENSUAL = 0", "CK_SIMULACION_CUOTA")]
    [InlineData("INTERESES = -1", "CK_SIMULACION_")]
    [InlineData("SEGUROS = -1", "CK_SIMULACION_")]
    [InlineData("CARGOS = -1", "CK_SIMULACION_")]
    [InlineData("TOTAL_PAGAR = TOTAL_PAGAR + 1", "CK_SIMULACION_TOTAL")]
    public async Task Las_restricciones_de_DAT_02_se_aplican(string cambio, string restriccion)
    {
        var s = Datos.Simulacion();
        await CrearAsync(s);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<SimulacionDbContext>();
        var sql = $"UPDATE MS07.SIMULACION SET {cambio} WHERE ID_SIMULACION = {{0}}";

        var actualizar = () => contexto.Database.ExecuteSqlRawAsync(sql, [s.IdSimulacion.ToByteArray()], Cancelacion);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task C4_dos_peticiones_simultaneas_guardan_una_y_publican_un_solo_evento()
    {
        var comando = new CalcularSimulacionComando(Guid.NewGuid(), Guid.NewGuid(), "MICRO", 5000, 24);
        var ambas = new Barrera();

        var resultados = await Task.WhenAll(CalcularAsync(comando, ambas), CalcularAsync(comando, ambas));

        resultados.Select(r => r.TotalPagar).Should().AllBeEquivalentTo(5945.56m);
        var recibidos = new List<JsonElement>();
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (recibidos.Count == 0 && DateTime.UtcNow < limite)
        {
            await Task.Delay(500, Cancelacion);
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync("prueba.calculada", autoAck: true) is { } mensaje)
                {
                    var evento = JsonElement.Parse(mensaje.Body.Span);
                    if (evento.GetProperty("idSimulacion").GetGuid() == comando.IdSimulacion)
                    {
                        recibidos.Add(evento);
                    }
                }
            });
        }

        recibidos.Should().ContainSingle();
        recibidos[0].GetProperty("versionLinea").GetString().Should().Be("v1");
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<SimulacionDbContext>();
        var id = comando.IdSimulacion.ToString()!;
        var outbox = await contexto.Outbox.AsNoTracking().ToListAsync(Cancelacion);
        outbox.Count(m => m.Contenido.Contains(id, StringComparison.OrdinalIgnoreCase)).Should().Be(1);
    }

    private async Task<Dtos.V1.SimulacionDto> CalcularAsync(CalcularSimulacionComando comando, ICatalogoLineas lineas)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var manejador = new CalcularSimulacionManejador(
            servicios.GetRequiredService<ISimulacionRepositorio>(),
            lineas,
            servicios.GetRequiredService<IEventPublisher>(),
            TimeProvider.System
        );
        return (await manejador.HandleAsync(comando, Cancelacion)).Valor;
    }

    private async Task CrearAsync(Models.Simulacion s)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISimulacionRepositorio>();
        repositorio.Agregar(s);
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeTrue();
    }

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    /// <summary>MS-08 que no responde hasta que las dos peticiones hayan visto que no existe.</summary>
    private sealed class Barrera : ICatalogoLineas
    {
        private readonly TaskCompletionSource _ambas = new();
        private readonly CatalogoFalso _lineas = new();
        private int _llegadas;

        public Task<ValueObjects.LineaVigente?> ObtenerAsync(string codigo, CancellationToken cancelacion) =>
            _lineas.ObtenerAsync(codigo, cancelacion);

        public async Task<Condiciones?> CondicionesAsync(
            string codigo,
            decimal monto,
            int plazo,
            CancellationToken cancelacion
        )
        {
            if (Interlocked.Increment(ref _llegadas) == 2)
            {
                _ambas.SetResult();
            }

            await _ambas.Task.WaitAsync(cancelacion);
            return await _lineas.CondicionesAsync(codigo, monto, plazo, cancelacion);
        }
    }
}
