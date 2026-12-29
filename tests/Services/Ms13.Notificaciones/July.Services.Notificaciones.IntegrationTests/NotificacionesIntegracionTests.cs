using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Features.EntregarAviso.V1;
using July.Services.Notificaciones.Features.MarcarLeido.V1;
using July.Services.Notificaciones.Features.RecibirAviso.V1;
using July.Services.Notificaciones.Models;
using July.Services.Notificaciones.Shared.Data;
using July.Services.Notificaciones.Shared.Extensions;
using July.Services.Notificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;
using Cqrs = July.BuildingBlocks.Core.Cqrs;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Notificaciones.IntegrationTests;

/// <summary>MS-13 tal como lo compone <c>AddNotificaciones</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class NotificacionesIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string? _cadena;

    private readonly ServicioFalso _servicio = new();
    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms13");
        _host = Componer(trabajos: false);
        await _host.Services.MigrarAsync<NotificacionesDbContext>(Cancelacion);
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
        var contexto = alcance.ServiceProvider.GetRequiredService<NotificacionesDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Theory]
    [InlineData("ESTADO = 'OTRO'", "CK_AVISO_ESTADO")]
    [InlineData("ROL_DESTINO = NULL", "CK_AVISO_DESTINO")]
    [InlineData("ID_COLABORADOR = ID_AVISO", "CK_AVISO_DESTINO")]
    public async Task Las_restricciones_se_aplican(string cambio, string restriccion)
    {
        var id = await RecibirAsync(Datos.Pedido());
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<NotificacionesDbContext>();
        var sql = $"UPDATE MS13.AVISO SET {cambio} WHERE ID_AVISO = {{0}}";

        var actualizar = () => contexto.Database.ExecuteSqlRawAsync(sql, [id.ToByteArray()], Cancelacion);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task Dos_replicas_del_trabajo_no_envian_dos_veces_y_queda_el_intento()
    {
        var id = await RecibirAsync(Datos.Pedido());

        var envios = await Task.WhenAll(EntregarAsync(id), EntregarAsync(id));

        envios.Should().ContainSingle(e => e);
        _servicio.Enviados.Count(a => a.IdAviso == id).Should().Be(1);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<NotificacionesDbContext>();
        (await contexto.Envios.AsNoTracking().Where(e => e.IdAviso == id).ToListAsync(Cancelacion))
            .Should()
            .ContainSingle()
            .Which.Resultado.Should()
            .Be(EstadoAviso.Enviado);
        (await EventosAsync("ms13.notificacion-enviada", id)).Should().Be(1);
        (await contexto.Avisos.AsNoTracking().SingleAsync(a => a.Id == id, Cancelacion))
            .Estado.Should()
            .Be(EstadoAviso.Enviado);
    }

    [Fact]
    public async Task La_caida_del_servicio_queda_registrada_y_al_volver_se_envia()
    {
        var id = await RecibirAsync(Datos.Pedido());
        _servicio.Fallos = 1;

        (await EntregarAsync(id)).Should().BeFalse();
        (await EntregarAsync(id)).Should().BeFalse("todavía no vence la espera");
        await Task.Delay(TimeSpan.FromSeconds(1.5), Cancelacion);
        (await EntregarAsync(id)).Should().BeTrue();

        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<NotificacionesDbContext>();
        var envios = await contexto
            .Envios.AsNoTracking()
            .Where(e => e.IdAviso == id)
            .OrderBy(e => e.Intento)
            .ToListAsync(Cancelacion);
        envios
            .Select(e => (e.Intento, e.Resultado, e.Motivo))
            .Should()
            .Equal((1, EstadoAviso.Fallido, "SERVICIO_NO_DISPONIBLE"), (2, EstadoAviso.Enviado, null));
    }

    [Fact]
    public async Task La_consulta_filtra_por_persona_rol_agencia_lectura_y_fecha_y_leer_dos_veces_es_una()
    {
        var yo = Guid.NewGuid();
        var personal = await RecibirAsync(Datos.Pedido(null, yo));
        var deLoja = await RecibirAsync(Datos.Pedido(RolColaborador.Agencia, agencia: "LOJA"));
        var deTodas = await RecibirAsync(Datos.Pedido(RolColaborador.Agencia));
        var deOtra = await RecibirAsync(Datos.Pedido(RolColaborador.Agencia, agencia: "CATAMAYO"));
        var ajeno = await RecibirAsync(Datos.Pedido(null, Guid.NewGuid()));
        var lector = new Lector(yo, [RolColaborador.Agencia], "LOJA");

        var lecturas = await Task.WhenAll(MarcarAsync(deLoja, lector), MarcarAsync(deLoja, lector));

        lecturas.Should().OnlyContain(l => l.Exito);
        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IAvisoRepositorio>();
        var todos = await repositorio.ListarAsync(lector, false, null, 50, Cancelacion);
        var ids = todos.Select(a => a.Aviso.Id).ToList();
        ids.Should().Contain([personal, deLoja, deTodas]).And.NotContain([deOtra, ajeno]);
        todos.Select(a => a.Aviso.CreadoEn).Should().BeInDescendingOrder();
        todos.Single(a => a.Aviso.Id == deLoja).LeidoEn.Should().NotBeNull();
        todos.Single(a => a.Aviso.Id == personal).LeidoEn.Should().BeNull();
        (await repositorio.ListarAsync(lector, true, null, 50, Cancelacion))
            .Select(a => a.Aviso.Id)
            .Should()
            .Contain([personal, deTodas])
            .And.NotContain(deLoja);
        var corte = todos.Single(a => a.Aviso.Id == deTodas).Aviso.CreadoEn;
        (await repositorio.ListarAsync(lector, false, corte, 50, Cancelacion))
            .Select(a => a.Aviso.Id)
            .Should()
            .Contain(personal)
            .And.NotContain(deTodas);
        (await repositorio.ListarAsync(new(Guid.NewGuid(), [], null), false, null, 50, Cancelacion)).Should().BeEmpty();
        (await repositorio.PendientesAsync(DateTimeOffset.UtcNow.AddSeconds(1), 1000, Cancelacion))
            .Should()
            .Contain([personal, deLoja]);
    }

    [Fact]
    public async Task Por_el_broker_un_aviso_repetido_se_entrega_una_vez_y_uno_sin_destino_no_se_guarda()
    {
        await _host.StopAsync(Cancelacion);
        _host.Dispose();
        _host = Componer(trabajos: true);
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(() => ConsumidorListoAsync("ms13-notificaciones.ms13.enviar-aviso"));
        var invalido = Datos.Pedido(RolColaborador.Asesor, Guid.NewGuid());
        var pedido = Datos.Pedido(RolColaborador.ComiteCredito);

        await PublicarAsync(invalido);
        await PublicarAsync(pedido);
        await PublicarAsync(pedido);

        await EsperarAsync(async () => await EventosAsync("ms13.notificacion-enviada", pedido.Id) > 0);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<NotificacionesDbContext>();
        _servicio.Enviados.Count(a => a.IdAviso == pedido.Id).Should().Be(1);
        (await contexto.Avisos.CountAsync(a => a.Id == invalido.Id, Cancelacion)).Should().Be(0);
        (await contexto.Inbox.CountAsync(m => m.EventoId == pedido.Id, Cancelacion)).Should().Be(1);
    }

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
                ["ConnectionStrings:ms13"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms13-notificaciones",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms13-notificaciones",
                ["Notificaciones:EsperaInicial"] = "00:00:01",
            }
        );
        builder.AddNotificaciones();
        builder.Services.AddSingleton<IServicioNotificaciones>(_servicio);
        if (trabajos)
        {
            builder.AddNotificacionesTrabajos();
        }

        return builder.Build();
    }

    private async Task<Guid> RecibirAsync(EnviarAviso pedido)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        await alcance
            .ServiceProvider.GetRequiredService<Cqrs.ICommandHandler<RecibirAvisoComando, bool>>()
            .HandleAsync(new(pedido), Cancelacion);
        return pedido.Id;
    }

    private async Task<bool> EntregarAsync(Guid id)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var manejador = alcance.ServiceProvider.GetRequiredService<Cqrs.ICommandHandler<EntregarAvisoComando, bool>>();
        return (await manejador.HandleAsync(new(id), Cancelacion)).Valor;
    }

    private async Task<July.BuildingBlocks.Core.Results.Result<Dtos.V1.AvisoDto>> MarcarAsync(Guid id, Lector lector)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var manejador = alcance.ServiceProvider.GetRequiredService<Cqrs.ICommandHandler<
            MarcarLeidoComando,
            Dtos.V1.AvisoDto
        >>();
        return await manejador.HandleAsync(new(id, lector), Cancelacion);
    }

    private async Task<int> EventosAsync(string clave, Guid aviso)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<NotificacionesDbContext>();
        var contenidos = await contexto
            .Outbox.Where(m => m.ClaveEnrutamiento == clave)
            .Select(m => m.Contenido)
            .ToListAsync(Cancelacion);
        return contenidos.Count(c => c.Contains(aviso.ToString(), StringComparison.Ordinal));
    }

    private Task PublicarAsync(IntegrationEvent evento) =>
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
}
