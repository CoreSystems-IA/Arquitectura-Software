using System.Text;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Canales.Contracts;
using July.Services.Canales.Dtos.V1;
using July.Services.Canales.Features;
using July.Services.Canales.Features.AbrirSesion.V1;
using July.Services.Canales.Features.EnviarMensaje.V1;
using July.Services.Canales.Features.RecibirMensajeWeb.V1;
using July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;
using July.Services.Canales.Shared.Clients;
using July.Services.Canales.Shared.Extensions;
using July.Services.Canales.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Tests.Shared.Fixtures;

namespace July.Services.Canales.IntegrationTests;

[Collection("redis")]
public sealed class RedisAdaptadoresTests(RedisFixture fixture) : IAsyncLifetime
{
    private ConnectionMultiplexer _redis = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private IDatabase Db => _redis.GetDatabase();

    public async ValueTask InitializeAsync()
    {
        _redis = await ConnectionMultiplexer.ConnectAsync(fixture.CadenaConexion + ",allowAdmin=true");
        await VaciarAsync();
    }

    public async ValueTask DisposeAsync() => await _redis.DisposeAsync();

    [Fact]
    public async Task Lo_encolado_se_lee_igual_y_al_confirmar_desaparece_pero_sigue_sin_admitir_el_duplicado()
    {
        var cola = Cola();
        var mensaje = Mensaje("a") with { Opciones = ["Sí"], Adjuntos = ["media-1"] };

        (await cola.EncolarAsync(mensaje, Cancelacion)).Should().BeTrue();

        var entrada = (await cola.LeerAsync(10, Cancelacion)).Should().ContainSingle().Subject;
        entrada.Mensaje.Should().BeEquivalentTo(mensaje);
        (await cola.ContarPendientesAsync(Cancelacion)).Should().Be(1, "leído no es confirmado");

        await cola.ConfirmarAsync([entrada.Id], Cancelacion);
        await cola.ConfirmarAsync([], Cancelacion);

        (await cola.ContarPendientesAsync(Cancelacion)).Should().Be(0);
        (await cola.LeerAsync(10, Cancelacion)).Should().BeEmpty();
        (await cola.EncolarAsync(mensaje, Cancelacion)).Should().BeFalse();
        var visto = _redis.GetServers()[0].Keys(pattern: "ms01:visto:*").Single();
        (await Db.KeyTimeToLiveAsync(visto)).Should().BeCloseTo(TimeSpan.FromDays(7), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task El_mismo_idExterno_a_la_vez_se_encola_una_sola_vez()
    {
        var cola = Cola();

        var resultados = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => cola.EncolarAsync(Mensaje("a"), Cancelacion))
        );

        resultados.Count(nuevo => nuevo).Should().Be(1);
        (await cola.ContarPendientesAsync(Cancelacion)).Should().Be(1);
    }

    [Fact]
    public async Task Si_falla_el_XADD_no_queda_marcado_como_visto()
    {
        var cola = Cola();
        await Db.StringSetAsync(ColaEntradaRedis.Clave, "no es un stream");

        var encolar = () => cola.EncolarAsync(Mensaje("a"), Cancelacion);
        await encolar.Should().ThrowAsync<RedisServerException>();

        await Db.KeyDeleteAsync(ColaEntradaRedis.Clave);
        (await cola.EncolarAsync(Mensaje("a"), Cancelacion)).Should().BeTrue();
    }

    [Fact]
    public async Task Lo_no_confirmado_se_vuelve_a_leer_antes_que_lo_nuevo_y_sin_pasar_del_maximo()
    {
        var cola = Cola();
        await EncolarAsync(cola, "a", "b", "c");

        var primera = await cola.LeerAsync(2, Cancelacion);
        Ids(primera).Should().Equal("a", "b");
        Ids(await cola.LeerAsync(2, Cancelacion)).Should().Equal("a", "b");

        await cola.ConfirmarAsync([primera[0].Id], Cancelacion);

        Ids(await cola.LeerAsync(2, Cancelacion)).Should().Equal("b", "c");
    }

    [Fact]
    public async Task Dos_replicas_a_la_vez_no_sacan_la_misma_entrada()
    {
        var (una, otra) = (Cola(), Cola());
        await EncolarAsync(una, [.. Enumerable.Range(0, 40).Select(i => $"{i}")]);

        var lotes = await Task.WhenAll(una.LeerAsync(25, Cancelacion), otra.LeerAsync(25, Cancelacion));

        lotes.SelectMany(l => l).Select(e => e.Id).Should().HaveCount(40).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Lo_de_una_replica_caida_lo_toma_otra_tras_el_tiempo_de_inactividad()
    {
        var caida = Cola();
        await EncolarAsync(caida, "a", "b");
        await caida.LeerAsync(10, Cancelacion);

        (await Cola().LeerAsync(10, Cancelacion)).Should().BeEmpty("aún puede estar procesándolas");

        await Task.Delay(300, Cancelacion);
        var viva = Cola(TimeSpan.FromMilliseconds(200));
        var tomadas = await viva.LeerAsync(10, Cancelacion);

        Ids(tomadas).Should().Equal("a", "b");
        await viva.ConfirmarAsync([.. tomadas.Select(e => e.Id)], Cancelacion);
        (await viva.ContarPendientesAsync(Cancelacion)).Should().Be(0);
    }

    [Theory]
    [InlineData("m", "no es json")]
    [InlineData("m", "null")]
    [InlineData("m", "{}")]
    [InlineData("otro", "x")]
    public async Task Una_entrada_ilegible_llega_sin_mensaje(string campo, string valor)
    {
        await Db.StreamAddAsync(ColaEntradaRedis.Clave, campo, valor);

        (await Cola().LeerAsync(10, Cancelacion)).Should().ContainSingle().Which.Mensaje.Should().BeNull();
    }

    [Fact]
    public async Task El_grupo_se_crea_si_falta_tambien_despues_de_un_FLUSHALL()
    {
        var cola = Cola();
        (await cola.LeerAsync(10, Cancelacion)).Should().BeEmpty();
        await VaciarAsync();
        (await cola.LeerAsync(10, Cancelacion)).Should().BeEmpty();
        await VaciarAsync();
        await EncolarAsync(cola, "a");

        Ids(await cola.LeerAsync(10, Cancelacion)).Should().Equal("a");
    }

    [Fact]
    public async Task La_sesion_se_guarda_por_su_huella_y_vence()
    {
        var sesiones = new SesionesWebRedis(_redis);
        await sesiones.GuardarAsync("larga", new("https://a.ec"), TimeSpan.FromHours(24), Cancelacion);
        await sesiones.GuardarAsync("corta", new("https://a.ec"), TimeSpan.FromMilliseconds(100), Cancelacion);

        (await sesiones.LeerAsync("larga", Cancelacion))!.PaginaOrigen.Should().Be("https://a.ec");
        (await Db.KeyTimeToLiveAsync("ms01:sesion:larga"))
            .Should()
            .BeCloseTo(TimeSpan.FromHours(24), TimeSpan.FromMinutes(1));
        await Task.Delay(300, Cancelacion);
        (await sesiones.LeerAsync("corta", Cancelacion)).Should().BeNull();
        (await sesiones.LeerAsync("ninguna", Cancelacion)).Should().BeNull();
    }

    [Fact]
    public async Task La_salida_web_va_en_orden_por_sesion_retoma_desde_una_posicion_y_vence_a_las_24_horas()
    {
        var salida = new SalidaWebRedis(_redis);
        await salida.DejarAsync("s1", Salida("1"), Cancelacion);
        await salida.DejarAsync("s1", Salida("2"), Cancelacion);
        await salida.DejarAsync("s2", Salida("ajeno"), Cancelacion);

        var todo = await salida.LeerAsync("s1", null, Cancelacion);

        todo.Select(e => e.Mensaje.Contenido).Should().Equal("1", "2");
        (await salida.LeerAsync("s1", todo[0].Id, Cancelacion))
            .Should()
            .ContainSingle()
            .Which.Id.Should()
            .Be(todo[1].Id);
        (await salida.LeerAsync("s1", todo[1].Id, Cancelacion)).Should().BeEmpty();
        (await salida.LeerAsync("ninguna", null, Cancelacion)).Should().BeEmpty();
        (await Db.KeyTimeToLiveAsync("ms01:salida:s1"))
            .Should()
            .BeCloseTo(TimeSpan.FromHours(24), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task La_salida_web_guarda_como_mucho_200_mensajes()
    {
        var salida = new SalidaWebRedis(_redis);
        for (var i = 1; i <= 210; i++)
        {
            await salida.DejarAsync("s", Salida($"{i}"), Cancelacion);
        }

        var guardado = await salida.LeerAsync("s", null, Cancelacion);

        guardado.Should().HaveCount(200);
        guardado[0].Mensaje.Contenido.Should().Be("11");
    }

    [Fact]
    public async Task El_aviso_se_marca_una_vez_por_remitente_hasta_que_vence()
    {
        var avisos = new AvisosEsperaRedis(_redis);
        var vigencia = TimeSpan.FromMilliseconds(200);

        (await avisos.MarcarAsync("r1", vigencia, Cancelacion)).Should().BeTrue();
        (await avisos.MarcarAsync("r1", vigencia, Cancelacion)).Should().BeFalse();
        (await avisos.MarcarAsync("r2", vigencia, Cancelacion)).Should().BeTrue();
        await Task.Delay(500, Cancelacion);
        (await avisos.MarcarAsync("r1", vigencia, Cancelacion)).Should().BeTrue();
    }

    [Fact]
    public void Sin_Redis_los_puertos_se_resuelven_igual()
    {
        using var servicios = new ServiceCollection()
            .AddSingleton(Options.Create(new OpcionesCanales()))
            .AddCanalesRedis("127.0.0.1:1,connectTimeout=100")
            .BuildServiceProvider();

        servicios.GetRequiredService<IColaEntrada>().Should().BeOfType<ColaEntradaRedis>();
    }

    [Fact]
    public async Task Ni_el_telefono_ni_el_token_quedan_en_claro_en_Redis()
    {
        var whatsapp = new CanalWhatsappEnMemoria();
        var colecciones = new ServiceCollection()
            .AddLogging()
            .AddSingleton(Options.Create(new OpcionesCanales { CapacidadPorMinuto = 1, OmitirFirmaWebhook = true }))
            .AddSingleton<ICanalWhatsapp>(whatsapp)
            .AddSingleton<IVerificadorFirmaWhatsapp>(new FirmaValida())
            .AddSingleton<IEventPublisher>(new OutboxEnMemoria())
            .AddSingleton(Datos.Cifrador())
            .AddCanalesRedis(fixture.CadenaConexion)
            .AddCanalesCasosDeUso();
        await using var servicios = colecciones.BuildServiceProvider();
        await using var alcance = servicios.CreateAsyncScope();
        Task<July.BuildingBlocks.Core.Results.Result<T>> ManejarAsync<TComando, T>(TComando comando)
            where TComando : ICommand<T> =>
            alcance
                .ServiceProvider.GetRequiredService<ICommandHandler<TComando, T>>()
                .HandleAsync(comando, Cancelacion);

        var token = (await ManejarAsync<AbrirSesionComando, SesionDto>(new("https://a.ec"))).Valor.TokenSesion;
        for (var i = 0; i < 4; i++)
        {
            await ManejarAsync<RecibirMensajeWebComando, bool>(new(token, $"m{i}", "Hola"));
            var cuerpo =
                $$$"""{"entry":[{"changes":[{"value":{"messages":[{"id":"w{{{i}}}","from":"{{{Datos.TelefonoMeta}}}","timestamp":"{{{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}}}","type":"text","text":{"body":"Hola"}}]}}]}]}""";
            await ManejarAsync<RecibirMensajeWhatsappComando, int>(new(Encoding.UTF8.GetBytes(cuerpo), null));
        }

        await ManejarAsync<EnviarMensajeComando, bool>(
            new(
                new(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TipoCanal.Web,
                    null,
                    Huella.De(token),
                    TipoMensaje.Texto,
                    "Respuesta",
                    [],
                    []
                )
            )
        );
        whatsapp.Enviados.Should().NotBeEmpty("así hay también una marca de aviso por teléfono");

        var volcado = new StringBuilder();
        var tipos = new HashSet<string>();
        foreach (var clave in _redis.GetServers()[0].Keys())
        {
            tipos.Add(((string)clave!).Split(':')[1]);
            volcado.Append((string?)clave).Append(' ');
            if (await Db.KeyTypeAsync(clave) == RedisType.Stream)
            {
                foreach (var valor in (await Db.StreamRangeAsync(clave)).SelectMany(e => e.Values))
                {
                    volcado.Append((string?)valor.Value);
                }
            }
            else
            {
                volcado.Append((string?)await Db.StringGetAsync(clave));
            }
        }

        tipos.Should().Contain(["entrada", "visto", "sesion", "salida", "aviso"]);
        volcado.ToString().Should().NotContain("991234567").And.NotContain(token);
    }

    private static MensajeEnCola Mensaje(string idExterno) =>
        new(
            Guid.CreateVersion7(),
            idExterno,
            TipoCanal.Web,
            null,
            "huella",
            TipoMensaje.Texto,
            "Hola",
            [],
            [],
            DateTimeOffset.UtcNow,
            null
        );

    private static MensajeSalida Salida(string contenido) =>
        new(Guid.NewGuid(), TipoMensaje.Texto, contenido, ["Sí"], []);

    private static IEnumerable<string> Ids(IEnumerable<EntradaCola> entradas) =>
        entradas.Select(e => e.Mensaje!.IdExterno);

    private static async Task EncolarAsync(ColaEntradaRedis cola, params string[] ids)
    {
        foreach (var id in ids)
        {
            (await cola.EncolarAsync(Mensaje(id), Cancelacion)).Should().BeTrue();
        }
    }

    private ColaEntradaRedis Cola(TimeSpan? inactividad = null) =>
        new(
            _redis,
            Options.Create(
                new OpcionesCanales { InactividadReclamo = inactividad ?? new OpcionesCanales().InactividadReclamo }
            )
        );

    private Task VaciarAsync() => _redis.GetServers()[0].FlushAllDatabasesAsync();

    private sealed class FirmaValida : IVerificadorFirmaWhatsapp
    {
        public bool VerificarAutenticidad(ReadOnlyMemory<byte> cuerpo, string? firma) => true;
    }
}
