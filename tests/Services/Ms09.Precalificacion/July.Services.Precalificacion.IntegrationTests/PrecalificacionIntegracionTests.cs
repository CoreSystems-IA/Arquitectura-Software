using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Dtos.V1;
using July.Services.Precalificaciones.Features.Precalificar.V1;
using July.Services.Precalificaciones.Features.PublicarRegla.V1;
using July.Services.Precalificaciones.Shared.Clients;
using July.Services.Precalificaciones.Shared.Data;
using July.Services.Precalificaciones.Shared.Extensions;
using July.Services.Precalificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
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

namespace July.Services.Precalificaciones.IntegrationTests;

/// <summary>MS-09 tal como lo compone <c>AddPrecalificacion</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class PrecalificacionIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static readonly string[] Claves =
    [
        "ms09.precalificacion-emitida",
        "ms09.caso-revision-abierto",
        "ms13.enviar-aviso",
    ];

    private static string? _cadena;

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms09");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms09"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms09-precalificacion",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms09-precalificacion",
            }
        );
        builder.AddPrecalificacion();
        _host = builder.Build();
        await _host.Services.MigrarAsync<PrecalificacionDbContext>(Cancelacion);
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.QueueDeclareAsync("prueba.ms09", durable: true, exclusive: false, autoDelete: false);
            foreach (var clave in Claves)
            {
                await canal.QueueBindAsync("prueba.ms09", "july.eventos", clave);
            }
        });
        await _host.StartAsync(Cancelacion);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task La_migracion_queda_aplicada_y_registra_los_clientes()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<PrecalificacionDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
        alcance.ServiceProvider.GetRequiredService<ISolicitudes>().Should().BeOfType<SolicitudesHttp>();
        alcance.ServiceProvider.GetRequiredService<ISimulaciones>().Should().BeOfType<SimulacionesHttp>();
        alcance.ServiceProvider.GetRequiredService<IProspectos>().Should().BeOfType<ProspectosHttp>();
    }

    [Fact]
    public async Task C1_las_reglas_van_y_vuelven_con_una_sola_vigente()
    {
        var primera = await PublicarAsync(0.15m);
        var segunda = await PublicarAsync(0.2m);

        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IReglaRepositorio>();
        var vigente = await repositorio.VigenteAsync(Cancelacion);
        var anterior = await repositorio.ObtenerAsync(primera.IdRegla, Cancelacion);

        (
            vigente!.IdRegla,
            vigente.PorcentajeMaximoCuota,
            vigente.EdadMinima,
            vigente.EdadMaxima,
            vigente.UmbralRevision
        )
            .Should()
            .Be((segunda.IdRegla, 0.2m, 18, 75, 0.9m));
        vigente.PublicadoPor.Should().Be(Datos.Comite);
        anterior!.Vigente.Should().BeFalse();
        (await repositorio.ContarAsync(Cancelacion)).Should().BeGreaterThanOrEqualTo(2);

        // Otra vigente choca con el índice único.
        repositorio.Agregar(Datos.Regla(version: "otra"));
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();
    }

    [Fact]
    public async Task Dos_publicaciones_simultaneas_quedan_con_una_sola_vigente()
    {
        await Task.WhenAll(PublicarAsync(0.1m), PublicarAsync(0.11m));

        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<PrecalificacionDbContext>();
        (await contexto.Reglas.CountAsync(r => r.Vigente, Cancelacion)).Should().Be(1);
    }

    [Theory]
    [InlineData("TIPO = 'PRIORIDAD'", "CK_REGLA_TIPO")]
    [InlineData("VERSION = NULL", "VERSION")]
    public async Task Las_restricciones_se_aplican(string cambio, string restriccion)
    {
        var regla = await PublicarAsync(0.15m);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<PrecalificacionDbContext>();
        var sql = $"UPDATE MS09.REGLA_NEGOCIO SET {cambio} WHERE ID_REGLA = {{0}}";

        var actualizar = () => contexto.Database.ExecuteSqlRawAsync(sql, [regla.IdRegla.ToByteArray()], Cancelacion);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task C3_y_C4_dos_peticiones_simultaneas_emiten_un_evento_un_caso_y_un_aviso()
    {
        await PublicarAsync(0.15m);
        var fuentes = FuentesFalsas.Confirmada(cuota: 200);
        var ambas = new Barrera(fuentes);

        var resultados = await Task.WhenAll(PrecalificarAsync(fuentes, ambas), PrecalificarAsync(fuentes, ambas));
        var despues = await PrecalificarAsync(fuentes, fuentes);

        resultados[0].Resultado.Should().Be(ResultadoPrecalificacion.ARevisar);
        resultados.Append(despues).Select(r => r.NumeroCasoRevision).Distinct().Should().ContainSingle();
        var numero = despues.NumeroCasoRevision!;
        var recibidos = new List<(string Clave, JsonElement Evento)>();
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (recibidos.Count < 3 && DateTime.UtcNow < limite)
        {
            await Task.Delay(500, Cancelacion);
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync("prueba.ms09", autoAck: true) is { } mensaje)
                {
                    var evento = JsonElement.Parse(mensaje.Body.Span);
                    if (evento.GetRawText().Contains(numero, StringComparison.Ordinal))
                    {
                        recibidos.Add((mensaje.RoutingKey, evento));
                    }
                }
            });
        }

        recibidos.Select(r => r.Clave).Should().BeEquivalentTo(Claves);
        var emitida = recibidos.Single(r => r.Clave == Claves[0]).Evento;
        emitida.GetProperty("factores").GetArrayLength().Should().Be(3);
        emitida.GetProperty("capacidadPago").GetDecimal().Should().Be(210m);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<PrecalificacionDbContext>();
        var outbox = await contexto.Outbox.AsNoTracking().ToListAsync(Cancelacion);
        outbox.Count(m => m.Contenido.Contains(numero, StringComparison.Ordinal)).Should().Be(3);
    }

    private async Task<ReglaDto> PublicarAsync(decimal porcentaje)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var manejador = new PublicarReglaManejador(
            alcance.ServiceProvider.GetRequiredService<IReglaRepositorio>(),
            TimeProvider.System
        );
        var resultado = await manejador.HandleAsync(
            new(new(Guid.NewGuid(), porcentaje, 18, 75, 0.9m), Datos.Comite),
            Cancelacion
        );
        return resultado.Valor;
    }

    private async Task<PrecalificacionDto> PrecalificarAsync(FuentesFalsas fuentes, IProspectos prospectos)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var manejador = new PrecalificarManejador(
            servicios.GetRequiredService<IReglaRepositorio>(),
            fuentes,
            fuentes,
            prospectos,
            servicios.GetRequiredService<IEmisiones>(),
            servicios.GetRequiredService<IEventPublisher>(),
            TimeProvider.System
        );
        return (await manejador.HandleAsync(new(fuentes.IdSolicitud), Cancelacion)).Valor;
    }

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    /// <summary>
    /// MS-04 que no responde hasta que las dos peticiones estén a la vez dentro: las dos publican lo mismo y una
    /// choca con el outbox.
    /// </summary>
    private sealed class Barrera(IProspectos fuentes) : IProspectos
    {
        private readonly TaskCompletionSource _ambas = new();
        private int _llegadas;

        public async Task<ProspectoLeido?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion)
        {
            if (Interlocked.Increment(ref _llegadas) >= 2)
            {
                _ambas.TrySetResult();
            }

            await _ambas.Task.WaitAsync(cancelacion);
            return await fuentes.ObtenerAsync(idProspecto, cancelacion);
        }
    }
}
