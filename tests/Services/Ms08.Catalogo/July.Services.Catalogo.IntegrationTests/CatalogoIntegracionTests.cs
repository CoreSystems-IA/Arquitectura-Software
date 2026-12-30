using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Data;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Catalogo.Features.AplicarTasa.V1;
using July.Services.Catalogo.Features.PublicarLinea.V1;
using July.Services.Catalogo.Models;
using July.Services.Catalogo.Shared.Clients;
using July.Services.Catalogo.Shared.Data;
using July.Services.Catalogo.Shared.Extensions;
using July.Services.Catalogo.TestShared;
using July.Services.Shared.Conversaciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using StackExchange.Redis;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]
[assembly: AssemblyFixture(typeof(RedisFixture))]

namespace July.Services.Catalogo.IntegrationTests;

/// <summary>MS-08 tal como lo compone <c>AddCatalogo</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class CatalogoIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq, RedisFixture redis)
    : IAsyncLifetime
{
    private const string Cola = "ms08-catalogo.ms02.valor-publicado";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string? _cadena;

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms08");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms08"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["ConnectionStrings:redis"] = redis.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms08-catalogo",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["RabbitMq:EsperaReintento"] = "00:00:00.100",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms08-catalogo",
            }
        );
        builder.AddCatalogo();
        _host = builder.Build();
        await _host.Services.MigrarAsync<CatalogoDbContext>(Cancelacion);

        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^ms08-catalogo\\.",
            "{\"dead-letter-exchange\":\"july.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.ExchangeDeclareAsync("july.fallidos", ExchangeType.Fanout, durable: true);
            await EscucharAsync(canal, "fallidos", "july.fallidos", string.Empty);
            await EscucharAsync(canal, "prueba.publicado", "july.eventos", "ms08.catalogo-publicado");
        });
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(ConsumidorListoAsync);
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
        var contexto = alcance.ServiceProvider.GetRequiredService<CatalogoDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task Todas_las_columnas_y_tablas_hijas_van_y_vuelven()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.156m);
        var peticion = Datos.Peticion(codigo) with
        {
            Nombre = new string('ñ', LineaCredito.LargoNombre),
            PalabrasClave = [new string('ó', LineaCredito.LargoPalabra), "a"],
            Requisitos = [new string('é', LineaCredito.LargoRequisito), "segundo"],
            SeguroTasaMensual = 0.0007m,
            CargosFijos = 12.50m,
        };

        var publicada = await PublicarAsync(peticion);

        var leida = await ConRepositorioAsync(r => r.BuscarVigenteAsync(codigo, Cancelacion));
        LineaDto.De(leida!).Should().BeEquivalentTo(publicada.Valor, o => o.WithStrictOrdering());
        leida!.PublicadoPor.Should().Be(Datos.Productos);
        var porId = await ConRepositorioAsync(r => r.ObtenerVersionAsync(peticion.IdLineaVersion!.Value, Cancelacion));
        porId!.Codigo.Should().Be(codigo);
        var vigentes = await ConRepositorioAsync(r => r.VigentesAsync(Cancelacion));
        vigentes.Select(v => v.Codigo).Should().Contain(codigo).And.BeInAscendingOrder(StringComparer.Ordinal);
        (await ConRepositorioAsync(r => r.CodigosAsync(Cancelacion))).Should().Contain(codigo);
        (await ConRepositorioAsync(r => r.ContarVersionesAsync(codigo, Cancelacion))).Should().Be(1);
        (await ConRepositorioAsync(r => r.BuscarVigenteAsync("NADA", Cancelacion))).Should().BeNull();
        (await ConRepositorioAsync(r => r.ObtenerVersionAsync(Guid.NewGuid(), Cancelacion))).Should().BeNull();
        (await ConRepositorioAsync(r => r.TasaAsync("NADA", Cancelacion))).Should().BeNull();
    }

    [Fact]
    public async Task La_consulta_sale_de_la_cache_hasta_que_se_confirma_un_cambio()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        var publicada = await PublicarAsync(Datos.Peticion(codigo));
        await LeidaAsync(codigo);

        // Un cambio por fuera del servicio no invalida: lo que se lee viene de Redis.
        await SqlAsync(
            "UPDATE LINEA_CREDITO_VERSION SET CARGOS_FIJOS = 7 WHERE ID_LINEA_VERSION = {0}",
            publicada.Valor.IdLineaVersion.ToByteArray()
        );
        var enCache = await LeidaAsync(codigo);
        LineaDto.De(enCache).Should().BeEquivalentTo(publicada.Valor, o => o.WithStrictOrdering());

        // La tasa llega por el camino que guarda el contexto sin pasar por GuardarAsync.
        await TasaAsync(codigo, 0.18m);
        var trasTasa = await LeidaAsync(codigo);
        trasTasa.Tasa.Should().Be(0.18m);
        trasTasa.CargosFijos.Should().Be(7);

        await PublicarAsync(Datos.Peticion(codigo));
        (await LeidaAsync(codigo)).Version.Should().Be("v3");
    }

    [Fact]
    public async Task Sin_Redis_se_publica_y_se_lee_de_Oracle()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        await using var caido = await ConnectionMultiplexer.ConnectAsync(
            "localhost:1,abortConnect=false,connectTimeout=100"
        );
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = ActivatorUtilities.CreateInstance<RepositorioConCache>(
            alcance.ServiceProvider,
            alcance.ServiceProvider.GetRequiredService<LineaRepositorio>(),
            (IConnectionMultiplexer)caido
        );
        await PublicarAsync(Datos.Peticion(codigo), _ => repositorio);

        var vigentes = await repositorio.VigentesAsync(Cancelacion);

        vigentes.Select(v => v.Codigo).Should().Contain(codigo);
    }

    [Fact]
    public async Task Solo_una_version_vigente_por_linea()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        var primera = await PublicarAsync(Datos.Peticion(codigo));
        var segunda = await PublicarAsync(Datos.Peticion(codigo));

        segunda.Valor.Version.Should().Be("v2");
        (await VigentesDeAsync(codigo)).Should().ContainSingle().Which.Version.Should().Be("v2");
        var activarDos = () =>
            SqlAsync(
                "UPDATE LINEA_CREDITO_VERSION SET VIGENTE = 1 WHERE ID_LINEA_VERSION = {0}",
                primera.Valor.IdLineaVersion.ToByteArray()
            );
        (await activarDos.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain("UX_LINEA_VIGENTE");
    }

    [Theory]
    [InlineData("TASA = 1", "CK_LINEA_TASA")]
    [InlineData("MONTO_MINIMO = 0", "CK_LINEA_MONTO_MINIMO")]
    [InlineData("MONTO_MAXIMO = 1", "CK_LINEA_MONTOS")]
    [InlineData("SEGURO_TASA_MENSUAL = -1", "CK_LINEA_SEGURO")]
    [InlineData("CARGOS_FIJOS = -1", "CK_LINEA_CARGOS")]
    public async Task Las_restricciones_de_DAT_02_se_aplican(string cambio, string restriccion)
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        var linea = await PublicarAsync(Datos.Peticion(codigo));

        var actualizar = () =>
            SqlAsync(
                $"UPDATE LINEA_CREDITO_VERSION SET {cambio} WHERE ID_LINEA_VERSION = {{0}}",
                linea.Valor.IdLineaVersion.ToByteArray()
            );

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task Una_clave_repetida_descarta_la_version_su_evento_y_deja_el_contexto_limpio()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        await PublicarAsync(Datos.Peticion(codigo));
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ILineaRepositorio>();
        var contexto = alcance.ServiceProvider.GetRequiredService<CatalogoDbContext>();
        repositorio.Agregar(Datos.Version(codigo)); // vigente y v1 repetidas

        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();

        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    /// <summary>Un cambio de tasa confirma mientras se publica: la versión nueva lleva la tasa nueva.</summary>
    [Fact]
    public async Task Un_cambio_de_tasa_durante_una_publicacion_no_deja_la_tasa_vieja()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        await PublicarAsync(Datos.Peticion(codigo));

        var resultado = await PublicarAsync(Datos.Peticion(codigo), r => new RepositorioIntervenido(r)
        {
            TrasLeerTasa = () => TasaAsync(codigo, 0.18m),
        });

        resultado.Valor.Tasa.Should().Be(0.18m);
        resultado.Valor.Version.Should().Be("v3");
        (await VigentesDeAsync(codigo)).Should().ContainSingle().Which.Tasa.Should().Be(0.18m);
    }

    /// <summary>
    /// La primera publicación confirma mientras se aplica la tasa: el consumidor no vio ninguna línea y solo la
    /// revisión de la tasa lo hace fallar y reintentar.
    /// </summary>
    [Fact]
    public async Task Una_publicacion_durante_un_cambio_de_tasa_no_deja_la_tasa_vieja()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<CatalogoDbContext>();
        await AplicarAsync(alcance.ServiceProvider, codigo, 0.18m);
        (await PublicarAsync(Datos.Peticion(codigo))).Valor.Tasa.Should().Be(0.16m);

        var guardar = () => contexto.SaveChangesAsync(Cancelacion);

        await guardar.Should().ThrowAsync<DbUpdateConcurrencyException>();
        await TasaAsync(codigo, 0.18m);
        (await VigentesDeAsync(codigo)).Should().ContainSingle().Which.Tasa.Should().Be(0.18m);
    }

    [Fact]
    public async Task Dos_publicaciones_simultaneas_de_una_linea_dejan_una_vigente()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        // Ninguna guarda hasta que las dos hayan leído la tasa.
        var ambas = new TaskCompletionSource();
        var leyendo = 0;
        Task Esperar()
        {
            if (Interlocked.Increment(ref leyendo) == 2)
            {
                ambas.SetResult();
            }

            return ambas.Task;
        }

        var resultados = await Task.WhenAll(
            PublicarAsync(Datos.Peticion(codigo), r => new RepositorioIntervenido(r) { TrasLeerTasa = Esperar }),
            PublicarAsync(Datos.Peticion(codigo), r => new RepositorioIntervenido(r) { TrasLeerTasa = Esperar })
        );

        resultados.Select(r => r.Valor.Version).Should().BeEquivalentTo("v1", "v2");
        (await VigentesDeAsync(codigo)).Should().ContainSingle().Which.Version.Should().Be("v2");
    }

    [Fact]
    public async Task ValorPublicado_entregado_dos_veces_publica_una_version_y_CatalogoPublicado_sale_al_broker()
    {
        var codigo = Codigo();
        await TasaAsync(codigo, 0.16m);
        await PublicarAsync(Datos.Peticion(codigo));
        var evento = Valor(codigo, "17.50");

        await PublicarEventoAsync(evento);
        await PublicarEventoAsync(evento);
        // Llega después por la misma cola y es anterior en fecha: la tasa no retrocede.
        var viejo = Valor(codigo, "10") with { OcurridoEn = evento.OcurridoEn.AddMinutes(-5) };
        await PublicarEventoAsync(viejo);
        await EsperarAsync(() => ProcesadoAsync(viejo.Id));

        var vigente = (await VigentesDeAsync(codigo)).Should().ContainSingle().Which;
        (vigente.Version, vigente.Tasa, vigente.PublicadoPor).Should().Be(("v2", 0.175m, evento.AprobadoPor));
        vigente.Plazos.Should().Equal(6, 12, 18);
        vigente.Requisitos.Should().Equal("Cédula", "RUC");
        var publicados = new List<JsonElement>();
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync("prueba.publicado", autoAck: true) is { } mensaje)
                {
                    publicados.Add(JsonElement.Parse(mensaje.Body.Span));
                }
            });
            return publicados.Count(p => p.GetProperty("codigo").GetString() == codigo) == 2;
        });
        publicados
            .Last(p => p.GetProperty("codigo").GetString() == codigo)
            .GetProperty("tasa")
            .GetDecimal()
            .Should()
            .Be(0.175m);
    }

    [Fact]
    public async Task Una_tasa_no_numerica_va_a_fallidos()
    {
        var evento = Valor(Codigo(), "mucho");

        await PublicarEventoAsync(evento);

        string? fallido = null;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("fallidos", autoAck: true))?.BasicProperties.MessageId
            );
            return fallido == evento.Id.ToString();
        });
        (await ProcesadoAsync(evento.Id)).Should().BeFalse();
    }

    /// <summary>Solo letras: las pruebas comparten el esquema y la clave de tasa sale del código.</summary>
    private static string Codigo() =>
        System.Security.Cryptography.RandomNumberGenerator.GetString("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 12);

    private static ValorPublicado Valor(string codigo, string valor) =>
        new(Guid.NewGuid(), "tasa" + codigo, valor, "v1", Guid.NewGuid(), Guid.NewGuid());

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

    private static Task<Result<bool>> AplicarAsync(IServiceProvider servicios, string codigo, decimal tasa) =>
        new AplicarTasaManejador(
            servicios.GetRequiredService<ILineaRepositorio>(),
            servicios.GetRequiredService<IEventPublisher>(),
            TimeProvider.System
        ).HandleAsync(
            new(Valor(codigo, (tasa * 100).ToString(System.Globalization.CultureInfo.InvariantCulture))),
            Cancelacion
        );

    /// <summary>Aplica una tasa y guarda, como el consumidor.</summary>
    private async Task TasaAsync(string codigo, decimal tasa)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        (await AplicarAsync(alcance.ServiceProvider, codigo, tasa)).Exito.Should().BeTrue();
        await alcance.ServiceProvider.GetRequiredService<CatalogoDbContext>().SaveChangesAsync(Cancelacion);
    }

    private async Task<Result<LineaDto>> PublicarAsync(
        PublicarLineaPeticion peticion,
        Func<ILineaRepositorio, ILineaRepositorio>? intervenir = null
    )
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var servicios = alcance.ServiceProvider;
        var repositorio = servicios.GetRequiredService<ILineaRepositorio>();
        var manejador = new PublicarLineaManejador(
            intervenir?.Invoke(repositorio) ?? repositorio,
            servicios.GetRequiredService<IEventPublisher>(),
            TimeProvider.System
        );
        return await manejador.HandleAsync(new(peticion, Datos.Productos), Cancelacion);
    }

    private async Task<T> ConRepositorioAsync<T>(Func<ILineaRepositorio, Task<T>> accion)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await accion(alcance.ServiceProvider.GetRequiredService<ILineaRepositorio>());
    }

    private async Task<T> ConsultarAsync<T>(Func<CatalogoDbContext, Task<T>> consulta)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<CatalogoDbContext>());
    }

    /// <summary>Lo que ven las consultas: las vigentes del repositorio, con su caché.</summary>
    private async Task<LineaCredito> LeidaAsync(string codigo) =>
        (await ConRepositorioAsync(r => r.VigentesAsync(Cancelacion))).Single(l => l.Codigo == codigo);

    private Task<List<LineaCredito>> VigentesDeAsync(string codigo) =>
        ConsultarAsync(c => c.Versiones.Where(v => v.Codigo == codigo && v.Vigente).ToListAsync(Cancelacion));

    private Task<bool> ProcesadoAsync(Guid id) =>
        ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == id, Cancelacion));

    private Task<int> SqlAsync(string sql, byte[] id) =>
        ConsultarAsync(c => c.Database.ExecuteSqlRawAsync(sql, [id], Cancelacion));

    private Task PublicarEventoAsync(ValorPublicado evento) =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                evento.ClaveEnrutamiento,
                mandatory: true,
                new BasicProperties { MessageId = evento.Id.ToString() },
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evento, Json)),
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

    private async Task<bool> ConsumidorListoAsync()
    {
        var consumidores = 0u;
        try
        {
            await ConCanalAsync(async canal =>
                consumidores = (await canal.QueueDeclarePassiveAsync(Cola)).ConsumerCount
            );
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
        {
            return false;
        }

        return consumidores > 0;
    }

    private sealed class RepositorioIntervenido(ILineaRepositorio real) : ILineaRepositorio
    {
        private bool _intervenido;

        public required Func<Task> TrasLeerTasa { get; init; }

        public async Task<LineaTasa?> TasaAsync(string clave, CancellationToken cancelacion)
        {
            var tasa = await real.TasaAsync(clave, cancelacion);
            if (!_intervenido)
            {
                _intervenido = true;
                await TrasLeerTasa();
            }

            return tasa;
        }

        public Task<IReadOnlyList<LineaCredito>> VigentesAsync(CancellationToken cancelacion) =>
            real.VigentesAsync(cancelacion);

        public Task<LineaCredito?> BuscarVigenteAsync(string codigo, CancellationToken cancelacion) =>
            real.BuscarVigenteAsync(codigo, cancelacion);

        public Task<LineaCredito?> ObtenerVersionAsync(Guid idLineaVersion, CancellationToken cancelacion) =>
            real.ObtenerVersionAsync(idLineaVersion, cancelacion);

        public Task<IReadOnlyList<string>> CodigosAsync(CancellationToken cancelacion) =>
            real.CodigosAsync(cancelacion);

        public Task<int> ContarVersionesAsync(string codigo, CancellationToken cancelacion) =>
            real.ContarVersionesAsync(codigo, cancelacion);

        public void Agregar(LineaCredito version) => real.Agregar(version);

        public void Agregar(Linea linea) => real.Agregar(linea);

        public void Agregar(LineaTasa tasa) => real.Agregar(tasa);

        public Task<bool> GuardarAsync(CancellationToken cancelacion) => real.GuardarAsync(cancelacion);
    }
}
