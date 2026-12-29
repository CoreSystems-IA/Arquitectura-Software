using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Features.ConsultarAvisos.V1;
using July.Services.Notificaciones.Features.EntregarAviso.V1;
using July.Services.Notificaciones.Features.MarcarLeido.V1;
using July.Services.Notificaciones.Features.RecibirAviso.V1;
using July.Services.Notificaciones.Models;
using July.Services.Notificaciones.Shared.Extensions;
using July.Services.Notificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace July.Services.Notificaciones.UnitTests;

public class ManejadoresTests
{
    private readonly AvisosEnMemoria _avisos = new();
    private readonly ServicioFalso _servicio = new();
    private readonly RelojFijo _reloj = new(Datos.Ahora);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private EntregarAvisoManejador Entregar =>
        new(
            _avisos,
            _servicio,
            _avisos,
            _reloj,
            Options.Create(new OpcionesNotificaciones()),
            NullLogger<EntregarAvisoManejador>.Instance
        );

    [Theory]
    [InlineData(RolColaborador.Asesor, null)]
    [InlineData(RolColaborador.Agencia, "LOJA")]
    [InlineData(RolColaborador.JefeComercial, null)]
    [InlineData(RolColaborador.ProteccionDatos, null)]
    [InlineData(null, null)]
    public async Task C1_y_C3_envia_a_cada_destino_y_publica_NotificacionEnviada_sin_contenido(
        RolColaborador? rol,
        string? agencia
    )
    {
        Guid? colaborador = rol is null ? Datos.Asesor : null;
        var pedido = Datos.Pedido(rol, colaborador, agencia);

        (await RecibirAsync(pedido)).Should().BeTrue();
        (await EntregarAsync(pedido.Id)).Should().BeTrue();

        var enviado = _servicio.Enviados.Should().ContainSingle().Which;
        enviado.Should().Be(new AvisoSaliente(pedido.Id, rol, colaborador, agencia, Datos.Contenido));
        var evento = _avisos.Eventos.Should().ContainSingle().Which.Should().BeOfType<NotificacionEnviada>().Which;
        (evento.IdAviso, evento.RolDestino, evento.IdColaboradorDestino, evento.Agencia, evento.Intentos)
            .Should()
            .Be((pedido.Id, rol, colaborador, agencia, 1));
        evento.ToString().Should().NotContain(Datos.Contenido);
    }

    [Fact]
    public async Task Un_aviso_repetido_no_crea_otro_ni_se_reenvia()
    {
        var pedido = Datos.Pedido();
        await RecibirAsync(pedido);
        await EntregarAsync(pedido.Id);

        (await RecibirAsync(pedido)).Should().BeFalse();
        _reloj.Ahora = Datos.Ahora.AddDays(1);
        (await EntregarAsync(pedido.Id)).Should().BeFalse();

        _avisos.Filas.Should().ContainSingle();
        _servicio.Enviados.Should().ContainSingle();
    }

    [Fact]
    public async Task Recibir_con_otra_escritura_igual_adelantada_no_falla()
    {
        _avisos.Choques.Enqueue(() => { });

        (await RecibirAsync(Datos.Pedido())).Should().BeFalse();
    }

    [Fact]
    public async Task C2_la_caida_del_servicio_se_registra_espera_y_se_recupera()
    {
        var pedido = Datos.Pedido();
        await RecibirAsync(pedido);
        _servicio.Fallos = 1;

        (await EntregarAsync(pedido.Id)).Should().BeFalse();
        (await EntregarAsync(pedido.Id)).Should().BeFalse("todavía no vence la espera");
        _avisos.Eventos.Should().BeEmpty();
        _reloj.Ahora = Datos.Ahora.AddSeconds(30);
        (await EntregarAsync(pedido.Id)).Should().BeTrue();

        _avisos
            .Envios.Select(e => (e.Intento, e.Resultado, e.Motivo))
            .Should()
            .Equal((1, EstadoAviso.Fallido, "SERVICIO_NO_DISPONIBLE"), (2, EstadoAviso.Enviado, null));
        _avisos.Eventos.Should().ContainSingle().Which.Should().BeOfType<NotificacionEnviada>();
    }

    [Fact]
    public async Task C2_y_C3_agotados_los_intentos_publica_NotificacionFallida_una_vez()
    {
        var pedido = Datos.Pedido();
        await RecibirAsync(pedido);
        _servicio.Error = new InvalidOperationException(Datos.Contenido);

        for (var i = 0; i < 7; i++)
        {
            await EntregarAsync(pedido.Id);
            _reloj.Ahora = _reloj.Ahora.AddHours(1);
        }

        _avisos.Envios.Should().HaveCount(5).And.OnlyContain(e => e.Motivo == "ERROR_DEL_SERVICIO");
        _avisos.Filas.Single().Estado.Should().Be(EstadoAviso.Fallido);
        _avisos
            .Eventos.Should()
            .ContainSingle()
            .Which.Should()
            .BeOfType<NotificacionFallida>()
            .Which.Intentos.Should()
            .Be(5);
    }

    [Fact]
    public async Task Si_otra_replica_lo_reclama_antes_no_se_envia()
    {
        var pedido = Datos.Pedido();
        await RecibirAsync(pedido);
        _avisos.Choques.Enqueue(() => { });

        (await EntregarAsync(pedido.Id)).Should().BeFalse();
        (await EntregarAsync(Guid.NewGuid())).Should().BeFalse();

        _servicio.Enviados.Should().BeEmpty();
    }

    [Fact]
    public async Task El_trabajo_entrega_los_pendientes_y_un_fallo_no_toca_a_los_demas()
    {
        var servicios = new ServiceCollection().AddLogging().AddNotificacionesCasosDeUso();
        servicios.AddOptions<OpcionesNotificaciones>();
        servicios.AddSingleton<TimeProvider>(_reloj);
        servicios.AddSingleton<IAvisoRepositorio>(_avisos);
        servicios.AddSingleton<July.BuildingBlocks.Core.Messaging.IEventPublisher>(_avisos);
        servicios.AddSingleton<IServicioNotificaciones>(_servicio);
        await using var proveedor = servicios.BuildServiceProvider();
        _avisos.Agregar(Datos.Aviso());
        _avisos.Agregar(Datos.Aviso());
        _servicio.Fallos = 1;

        var trabajo = new EntregarPendientesManejador(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            _reloj,
            NullLogger<EntregarPendientesManejador>.Instance
        );
        var resultado = await trabajo.HandleAsync(new(), Cancelacion);

        resultado.Valor.Should().Be(1);
        _avisos.Envios.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(RolColaborador.Asesor, null, RolColaborador.Asesor, null, true)]
    [InlineData(RolColaborador.Asesor, null, RolColaborador.Marketing, null, false)]
    [InlineData(RolColaborador.Agencia, null, RolColaborador.Agencia, "LOJA", true)]
    [InlineData(RolColaborador.Agencia, "LOJA", RolColaborador.Agencia, "LOJA", true)]
    [InlineData(RolColaborador.Agencia, "LOJA", RolColaborador.Agencia, "CATAMAYO", false)]
    [InlineData(RolColaborador.Agencia, "LOJA", RolColaborador.Agencia, null, false)]
    [InlineData(RolColaborador.Agencia, "LOJA", RolColaborador.JefeComercial, "LOJA", false)]
    public void Cada_quien_ve_solo_lo_de_su_rol_y_agencia(
        RolColaborador destino,
        string? agencia,
        RolColaborador rol,
        string? suAgencia,
        bool ve
    )
    {
        new Lector(Guid.NewGuid(), [rol], suAgencia).Ve(Datos.Aviso(destino, agencia: agencia)).Should().Be(ve);
    }

    [Fact]
    public void Uno_personal_solo_lo_ve_su_destinatario()
    {
        var aviso = Datos.Aviso(null, Datos.Asesor);

        new Lector(Datos.Asesor, [], null).Ve(aviso).Should().BeTrue();
        new Lector(Guid.NewGuid(), [.. Enum.GetValues<RolColaborador>()], null).Ve(aviso).Should().BeFalse();
    }

    [Fact]
    public async Task Leer_es_por_persona_repetir_no_cambia_nada_y_uno_ajeno_no_existe()
    {
        var aviso = Datos.Aviso();
        _avisos.Agregar(aviso);
        var uno = new Lector(Datos.Asesor, [RolColaborador.Asesor], null);
        var otro = uno with { IdColaborador = Guid.NewGuid() };

        var primera = await MarcarAsync(aviso.Id, uno);
        _reloj.Ahora = Datos.Ahora.AddHours(1);
        var repetida = await MarcarAsync(aviso.Id, uno);

        repetida.Valor.Should().Be(primera.Valor);
        primera.Valor.LeidoEn.Should().Be(Datos.Ahora);
        _avisos.Lecturas.Should().ContainSingle();
        (await ListarAsync(uno, soloNoLeidos: true)).Should().BeEmpty();
        (await ListarAsync(uno)).Should().ContainSingle().Which.LeidoEn.Should().Be(Datos.Ahora);
        (await ListarAsync(otro, soloNoLeidos: true)).Should().ContainSingle();
        Error[] ajenos =
        [
            (await MarcarAsync(aviso.Id, uno with { Roles = [RolColaborador.Marketing] })).Error,
            (await MarcarAsync(Guid.NewGuid(), uno)).Error,
            (await MarcarAsync(aviso.Id, null)).Error,
        ];
        ajenos.Select(e => e.Codigo).Should().AllBe("MS13.AVISO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task Si_otra_lectura_igual_se_adelanta_devuelve_la_que_quedo()
    {
        var aviso = Datos.Aviso();
        _avisos.Agregar(aviso);
        var antes = Datos.Ahora.AddMinutes(-1);
        _avisos.Choques.Enqueue(() => _avisos.Lecturas.Add(new(aviso.Id, Datos.Asesor, antes)));

        var resultado = await MarcarAsync(aviso.Id, new(Datos.Asesor, [RolColaborador.Asesor], null));

        resultado.Valor.LeidoEn.Should().Be(antes);
    }

    [Fact]
    public async Task La_lista_va_de_50_en_50_del_mas_nuevo_al_mas_viejo()
    {
        for (var i = 0; i < 55; i++)
        {
            _avisos.Agregar(Datos.Aviso(en: Datos.Ahora.AddMinutes(i)));
        }

        var lector = new Lector(Datos.Asesor, [RolColaborador.Asesor], null);
        var primera = await ListarAsync(lector);
        var segunda = await ListarAsync(lector, antesDe: primera[^1].CreadoEn);

        primera.Should().HaveCount(50);
        primera.Select(a => a.CreadoEn).Should().BeInDescendingOrder();
        segunda.Should().HaveCount(5);
    }

    private async Task<bool> RecibirAsync(EnviarAviso pedido) =>
        (await new RecibirAvisoManejador(_avisos, _reloj).HandleAsync(new(pedido), Cancelacion)).Valor;

    private async Task<bool> EntregarAsync(Guid id) => (await Entregar.HandleAsync(new(id), Cancelacion)).Valor;

    private Task<Result<Dtos.V1.AvisoDto>> MarcarAsync(Guid id, Lector? lector) =>
        new MarcarLeidoManejador(_avisos, _reloj).HandleAsync(new(id, lector), Cancelacion);

    private async Task<IReadOnlyList<Dtos.V1.AvisoDto>> ListarAsync(
        Lector lector,
        bool soloNoLeidos = false,
        DateTimeOffset? antesDe = null
    ) => (await new ListarAvisosManejador(_avisos).HandleAsync(new(lector, soloNoLeidos, antesDe), Cancelacion)).Valor;
}
