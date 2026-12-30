using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.PublicarRegla.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Entrega.Features.SincronizarCrm.V1;
using July.Services.Entrega.Shared.Data;
using July.Services.Entrega.Shared.Extensions;
using July.Services.Entrega.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Prospectos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;
using Cqrs = July.BuildingBlocks.Core.Cqrs;
using Models = July.Services.Entrega.Models;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Entrega.IntegrationTests;

/// <summary>MS-11 tal como lo compone <c>AddEntrega</c>, con Oracle y RabbitMQ reales y dobles de lo que lee.</summary>
public sealed class EntregaIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static readonly string Llave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string? _cadena;

    private readonly FuentesFalsas _fuentes = new();
    private readonly CrmFalso _crm = new() { Prefijo = $"CRM-{Guid.NewGuid():N}" };
    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms11");
        _host = Componer(trabajos: false);
        await _host.Services.MigrarAsync<EntregaDbContext>(Cancelacion);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }

    [Fact]
    public async Task Dos_replicas_no_envian_dos_veces_y_dos_leads_comparten_registro_sin_repetir_idCRM()
    {
        var prospecto = Guid.NewGuid();
        var primero = Datos.Precalificado(prospecto: prospecto);
        var segundo = Datos.Precalificado(prospecto: prospecto);
        foreach (var evento in new[] { primero, segundo })
        {
            await RecibirAsync(evento);
            (await GenerarAsync(evento.IdLead)).Should().BeTrue();
        }

        var envios = await Task.WhenAll(EnviarAsync(primero.IdLead), EnviarAsync(primero.IdLead));
        (await EnviarAsync(segundo.IdLead)).Should().BeTrue();

        envios.Should().ContainSingle(e => e);
        _crm.Envios.Should().Be(2);
        var idCrm = _crm.Registros.Keys.Should().ContainSingle().Which;
        var (uno, otro) = (await EntregaAsync(primero.IdLead), await EntregaAsync(segundo.IdLead));
        (uno.IdCrm, uno.Estado).Should().Be((idCrm, Models.EstadoSincronizacion.Sincronizado));
        (otro.IdCrm, otro.IdCrmCompartido, otro.Estado)
            .Should()
            .Be(((string?)null, idCrm, Models.EstadoSincronizacion.Sincronizado));
        (await EventosAsync("ms11.lead-sincronizado", primero.IdLead)).Should().Be(1);

        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<ISincronizacionRepositorio>();
        var listados = await repositorio.ListarAsync(Models.EstadoSincronizacion.Sincronizado, 100, Cancelacion);
        listados.Select(e => e.IdLead).Should().Contain([primero.IdLead, segundo.IdLead]);
        (await repositorio.PendientesAsync(DateTimeOffset.UtcNow, 100, Cancelacion))
            .Should()
            .NotContain([primero.IdLead, segundo.IdLead]);
    }

    [Fact]
    public async Task La_migracion_queda_aplicada_y_sin_cambios_de_modelo_pendientes()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task La_identidad_va_cifrada_en_Oracle_y_los_datos_vuelven()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        (await GenerarAsync(evento.IdLead)).Should().BeTrue();

        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        var ficha = await contexto.Fichas.AsNoTracking().SingleAsync(f => f.IdLead == evento.IdLead, Cancelacion);
        var guardado = await contexto
            .Database.SqlQueryRaw<byte[]>(
                "SELECT CEDULA_CIFRADA AS \"Value\" FROM MS11.FICHA_LEAD WHERE ID_LEAD = {0}",
                evento.IdLead.ToByteArray()
            )
            .ToListAsync(Cancelacion);

        (ficha.Nombres, ficha.Cedula, ficha.Telefono, ficha.Correo)
            .Should()
            .Be((Datos.Nombres, Datos.Cedula, Datos.Telefono, Datos.Correo));
        (ficha.CapacidadPago, ficha.Tasa, ficha.CondicionSocio, ficha.Resultado)
            .Should()
            .Be((210m, 0.156m, CondicionSocio.Socio, ResultadoPrecalificacion.Apto));
        ficha.Factores.Should().Equal("Ya eres socio de la cooperativa.");
        ficha.DatosFaltantes.Should().BeEmpty();
        Encoding.UTF8.GetString(guardado.Single()).Should().NotContain(Datos.Cedula);
        var salida = await contexto.Outbox.AsNoTracking().Select(m => m.Contenido).ToListAsync(Cancelacion);
        Datos.Personales.Should().NotContain(d => salida.Any(c => c.Contains(d, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Las_reglas_van_y_vuelven_con_una_sola_vigente()
    {
        var resultados = await Task.WhenAll(PublicarAsync("1"), PublicarAsync("2"));
        var tercera = await PublicarAsync("3");

        await using var alcance = _host.Services.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IReglaRepositorio>();
        var vigente = (await repositorio.VigenteAsync(Cancelacion))!;
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();

        resultados.Should().NotContain(Guid.Empty);
        vigente.IdRegla.Should().Be(tercera);
        vigente.Parametros.Should().BeEquivalentTo(Datos.Criterios(reactivaciones: "3"));
        (await contexto.Reglas.CountAsync(r => r.Vigente, Cancelacion)).Should().Be(1);
        // Otra vigente choca con el índice único.
        repositorio.Agregar(Datos.Regla(version: "otra"));
        (await repositorio.GuardarAsync(Cancelacion)).Should().BeFalse();
    }

    [Theory]
    [InlineData("PRIORIDAD = 'OTRA', ID_REGLA_PRIORIDAD = ID_LEAD", "CK_FICHA_PRIORIDAD_VALOR")]
    [InlineData("PRIORIDAD = 'FRIO', ID_REGLA_PRIORIDAD = NULL", "CK_FICHA_PRIORIDAD")]
    public async Task Las_restricciones_se_aplican(string cambio, string restriccion)
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        var sql = $"UPDATE MS11.FICHA_LEAD SET {cambio} WHERE ID_LEAD = {{0}}";

        var actualizar = () => contexto.Database.ExecuteSqlRawAsync(sql, [evento.IdLead.ToByteArray()], Cancelacion);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task Dos_replicas_arman_la_ficha_y_los_eventos_salen_una_vez()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        // Ninguna guarda hasta que las dos hayan leído la ficha pendiente.
        var ambas = new TaskCompletionSource();
        var llegadas = 0;
        Task Esperar()
        {
            if (Interlocked.Increment(ref llegadas) == 2)
            {
                ambas.SetResult();
            }

            return ambas.Task;
        }

        var resultados = await Task.WhenAll(
            GenerarAsync(evento.IdLead, new Barrera(_fuentes, Esperar)),
            GenerarAsync(evento.IdLead, new Barrera(_fuentes, Esperar))
        );

        resultados.Should().ContainSingle(r => r);
        (await EventosAsync("ms11.ficha-generada", evento.IdLead)).Should().Be(1);
    }

    [Fact]
    public async Task Un_evento_que_llega_mientras_se_arma_no_se_pierde()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        var cita = new CitaReservada(Guid.NewGuid(), evento.IdLead, "LOJA", Datos.Ahora.AddDays(1));

        var armada = await GenerarAsync(evento.IdLead, new Barrera(_fuentes, () => RecibirAsync(cita)));

        armada.Should().BeFalse();
        (await GenerarAsync(evento.IdLead)).Should().BeTrue();
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        (await contexto.Fichas.AsNoTracking().SingleAsync(f => f.IdLead == evento.IdLead, Cancelacion))
            .Agencia.Should()
            .Be("LOJA");
    }

    [Fact]
    public async Task Cita_y_precalificacion_por_el_broker_desordenadas_y_repetidas_arman_una_ficha()
    {
        await PublicarAsync("3");
        await _host.StopAsync(Cancelacion);
        _host.Dispose();
        _host = Componer(trabajos: true);
        await _host.StartAsync(Cancelacion);
        var evento = Datos.Precalificado(en: DateTimeOffset.UtcNow);
        var cita = new CitaReservada(Guid.NewGuid(), evento.IdLead, "LOJA", DateTimeOffset.UtcNow.AddDays(1));
        foreach (
            var cola in new[]
            {
                "ms11-entrega.ms05.lead-precalificado",
                "ms11-entrega.ms10.cita-reservada",
                "ms11-entrega.ms04.consentimiento-retirado",
            }
        )
        {
            await EsperarAsync(() => ConsumidorListoAsync(cola));
        }

        await PublicarEventoAsync(cita);
        await PublicarEventoAsync(evento);
        await PublicarEventoAsync(evento);

        await EsperarAsync(async () => await EventosAsync("ms11.prioridad-calculada", evento.IdLead) > 0);
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        var ficha = await contexto.Fichas.AsNoTracking().SingleAsync(f => f.IdLead == evento.IdLead, Cancelacion);
        ficha.Prioridad.Should().Be(Prioridad.Caliente);
        (await contexto.Inbox.CountAsync(m => m.EventoId == evento.Id, Cancelacion)).Should().Be(1);

        // El mismo trabajo lo lleva al CRM; al retirar el consentimiento se cancela y se borran los datos.
        await EsperarAsync(async () => await EventosAsync("ms11.lead-sincronizado", evento.IdLead) > 0);
        _fuentes.Consentimiento = false;
        await PublicarEventoAsync(new ConsentimientoRetirado(evento.IdProspecto, "v1", TipoCanal.Whatsapp));
        await EsperarAsync(async () =>
            (await EntregaAsync(evento.IdLead)).Estado == Models.EstadoSincronizacion.Cancelado
        );
        (await contexto.Fichas.AsNoTracking().SingleAsync(f => f.IdLead == evento.IdLead, Cancelacion))
            .Cedula.Should()
            .BeNull();
    }

    [Fact]
    public async Task La_confirmacion_y_las_reactivaciones_agotadas_llegan_por_el_broker_a_la_ficha()
    {
        await _host.StartAsync(Cancelacion);
        var lead = Guid.NewGuid();
        await EsperarAsync(() => ConsumidorListoAsync("ms11-entrega.ms10.cita-confirmada"));
        await EsperarAsync(() => ConsumidorListoAsync($"ms11-entrega.{ReactivacionesAgotadas.Clave}"));

        await PublicarEventoAsync(new CitaConfirmada(Guid.NewGuid(), lead, "LOJA", DateTimeOffset.UtcNow.AddDays(1)));
        await PublicarEventoAsync(new ReactivacionesAgotadas(lead, null));

        await EsperarAsync(async () =>
        {
            await using var alcance = _host.Services.CreateAsyncScope();
            var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
            var ficha = await contexto.Fichas.AsNoTracking().SingleOrDefaultAsync(f => f.IdLead == lead, Cancelacion);
            return ficha is { CitaConfirmadaEn: not null, ReactivacionesAgotadasEn: not null };
        });
    }

    [Fact]
    public async Task El_cierre_llega_por_el_broker_y_el_motivo_va_cifrado()
    {
        var evento = Datos.Precalificado();
        await RecibirAsync(evento);
        _fuentes.EstadoDelLead = EstadoLead.Perdido;
        _fuentes.MotivoCierre = "Eligió otra entidad";
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(() => ConsumidorListoAsync($"ms11-entrega.{LeadCerrado.Clave}"));
        await PublicarEventoAsync(
            new LeadCerrado(evento.IdLead, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), EstadoLead.Perdido)
        );
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        await EsperarAsync(async () =>
            await contexto.Fichas.AsNoTracking().AnyAsync(f => f.IdLead == evento.IdLead && f.CerradoEn != null)
        );

        (await GenerarAsync(evento.IdLead)).Should().BeTrue();

        var ficha = await contexto.Fichas.AsNoTracking().SingleAsync(f => f.IdLead == evento.IdLead, Cancelacion);
        var guardado = await contexto
            .Database.SqlQueryRaw<byte[]>(
                "SELECT MOTIVO_CIERRE_CIFRADO AS \"Value\" FROM MS11.FICHA_LEAD WHERE ID_LEAD = {0}",
                evento.IdLead.ToByteArray()
            )
            .ToListAsync(Cancelacion);
        ficha.MotivoCierre.Should().Be("Eligió otra entidad");
        Encoding.UTF8.GetString(guardado.Single()).Should().NotContain("entidad");
    }

    private static async Task EsperarAsync(Func<Task<bool>> condicion)
    {
        var limite = DateTime.UtcNow.AddSeconds(40);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "la condición esperada no se cumplió a tiempo");
            await Task.Delay(200, Cancelacion);
        }
    }

    private async Task<bool> EnviarAsync(Guid lead)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var manejador = alcance.ServiceProvider.GetRequiredService<Cqrs.ICommandHandler<SincronizarCrmComando, bool>>();
        return (await manejador.HandleAsync(new(lead), Cancelacion)).Valor;
    }

    private async Task<Models.SincronizacionCrm> EntregaAsync(Guid lead)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        return await contexto.Sincronizaciones.AsNoTracking().SingleAsync(e => e.IdLead == lead, Cancelacion);
    }

    private IHost Componer(bool trabajos)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms11"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms11-entrega",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms11-entrega",
                ["Cifrado:Llaves:1"] = Llave,
                ["Cifrado:LlaveIndice"] = Llave,
            }
        );
        builder.AddEntrega();
        builder.Services.AddSingleton<IProspectos>(_fuentes);
        builder.Services.AddSingleton<ILeads>(_fuentes);
        builder.Services.AddSingleton<ISolicitudes>(_fuentes);
        builder.Services.AddSingleton<ISimulaciones>(_fuentes);
        builder.Services.AddSingleton<ICrmCooperativa>(_crm);
        if (trabajos)
        {
            builder.AddEntregaTrabajos();
        }

        return builder.Build();
    }

    private async Task RecibirAsync(IntegrationEvent evento)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        await alcance
            .ServiceProvider.GetRequiredService<Cqrs.ICommandHandler<RecibirEventoComando, bool>>()
            .HandleAsync(new(evento), Cancelacion);
        await alcance.ServiceProvider.GetRequiredService<EntregaDbContext>().SaveChangesAsync(Cancelacion);
    }

    private async Task<bool> GenerarAsync(Guid lead, IProspectos? prospectos = null)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var s = alcance.ServiceProvider;
        var manejador = ActivatorUtilities.CreateInstance<GenerarFichaManejador>(s, prospectos ?? _fuentes);
        return (await manejador.HandleAsync(new(lead), Cancelacion)).Valor;
    }

    private async Task<Guid> PublicarAsync(string reactivaciones)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var manejador = alcance.ServiceProvider.GetRequiredService<Cqrs.ICommandHandler<
            PublicarReglaComando,
            Dtos.V1.ReglaDto
        >>();
        var resultado = await manejador.HandleAsync(
            new(new(Guid.NewGuid(), Datos.Criterios(reactivaciones: reactivaciones)), Datos.Jefe),
            Cancelacion
        );
        return resultado.Valor.IdRegla;
    }

    private async Task<int> EventosAsync(string clave, Guid lead)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<EntregaDbContext>();
        var contenidos = await contexto
            .Outbox.Where(m => m.ClaveEnrutamiento == clave)
            .Select(m => m.Contenido)
            .ToListAsync(Cancelacion);
        return contenidos.Count(c => c.Contains(lead.ToString(), StringComparison.Ordinal));
    }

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

    /// <summary>MS-04 que antes de responder hace lo que habría pasado mientras tanto.</summary>
    private sealed class Barrera(IProspectos fuentes, Func<Task> antes) : IProspectos
    {
        public async Task<ProspectoLeido?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion)
        {
            await antes();
            return await fuentes.ObtenerAsync(idProspecto, cancelacion);
        }
    }
}
