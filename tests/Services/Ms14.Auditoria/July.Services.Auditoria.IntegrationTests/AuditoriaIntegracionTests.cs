using System.Text;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Features.ConsultarEmbudo.V1;
using July.Services.Auditoria.Features.ConsultarRecorrido.V1;
using July.Services.Auditoria.Features.VerificarCadena.V1;
using July.Services.Auditoria.Models;
using July.Services.Auditoria.Shared.Data;
using July.Services.Auditoria.Shared.Extensions;
using July.Services.Auditoria.TestShared;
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

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Auditoria.IntegrationTests;

/// <summary>MS-14 tal como lo compone <c>AddAuditoria</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class AuditoriaIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private const string Cola = "ms14-auditoria.#";

    private static string? _cadena;

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms14");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms14"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms14-auditoria",
                ["RabbitMq:EsperaReintento"] = "00:00:00.100",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms14-auditoria",
            }
        );
        builder.AddAuditoria();
        _host = builder.Build();
        await _host.Services.MigrarAsync<AuditoriaDbContext>(Cancelacion);
        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^ms14-",
            "{\"dead-letter-exchange\":\"july.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.fallidos", ExchangeType.Fanout, durable: true);
            await canal.QueueDeclareAsync("july.fallidos", durable: true, exclusive: false, autoDelete: false);
            await canal.QueueBindAsync("july.fallidos", "july.fallidos", string.Empty);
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
    public async Task La_migracion_queda_aplicada()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<AuditoriaDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task C1_a_C3_lo_que_pasa_por_el_broker_queda_encadenado_y_sin_datos_personales()
    {
        var lead = Guid.NewGuid();
        var muestras = Datos.Muestras(lead);

        foreach (var muestra in muestras)
        {
            await PublicarAsync(muestra);
        }

        await ProcesadosAsync(muestras);
        var (filas, vinculos) = await ConsultarAsync(async c =>
            (
                await c.Eventos.AsNoTracking().ToListAsync(Cancelacion),
                await c.Vinculos.AsNoTracking().CountAsync(Cancelacion)
            )
        );
        filas.Should().NotBeEmpty();
        vinculos.Should().BePositive();
        filas
            .SelectMany(f => new[] { f.ValorAnterior, f.ValorNuevo })
            .Should()
            .NotContain(v => v != null && (v.Contains("cédula") || v.Contains(Datos.Telefono) || v == Datos.Huella));

        // Lo leído de Oracle da la misma huella que lo escrito.
        (await VerificarAsync()).Integra.Should().BeTrue();

        var recorrido = await ConsultarAsync(async c =>
            (await new ConsultarRecorridoManejador(Repositorio(c)).HandleAsync(new(lead), Cancelacion)).Valor
        );
        recorrido
            .Select(e => e.Entidad)
            .Distinct()
            .Should()
            .BeEquivalentTo("Lead", "Conversacion", "Prospecto", "SolicitudCredito", "Simulacion", "Cita");
        var embudo = await ConsultarAsync(async c =>
            (
                await new ConsultarEmbudoManejador(Repositorio(c)).HandleAsync(
                    new(muestras.Min(m => m.OcurridoEn).AddSeconds(-1), null),
                    Cancelacion
                )
            ).Valor
        );
        (embudo.ConCita, embudo.EnGestion, embudo.Precalificados).Should().Be((1, 1, 1));
        var desde = muestras.Min(m => m.OcurridoEn).AddSeconds(-1);
        var enRango = await ConsultarAsync(c =>
            Repositorio(c).ListarAsync(new(null, null, desde, desde.AddHours(1), 0), 200, Cancelacion)
        );
        enRango.Should().NotBeEmpty();
        var antes = await ConsultarAsync(c =>
            Repositorio(c).ListarAsync(new("Lead", lead, null, desde.AddYears(-1), 0), 200, Cancelacion)
        );
        antes.Should().BeEmpty();
    }

    [Fact]
    public async Task El_valor_anterior_sale_de_la_fila_previa_y_un_repetido_no_duplica()
    {
        var (lead, prospecto, conversacion) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var registrado = new LeadRegistrado(lead, prospecto, conversacion, "MICRO", EstadoLead.Nuevo);
        var precalificado = new LeadPrecalificado(
            lead,
            prospecto,
            conversacion,
            "MICRO",
            ResultadoPrecalificacion.Apto
        );

        await PublicarAsync(registrado);
        await PublicarAsync(registrado);
        await PublicarAsync(precalificado);
        await ProcesadosAsync([precalificado]);

        var filas = await ConsultarAsync(c =>
            Repositorio(c).ListarAsync(new("Lead", lead, null, null, 0), 10, Cancelacion)
        );
        filas
            .Where(f => f.Atributo == "estado")
            .Select(f => (f.ValorAnterior, f.ValorNuevo))
            .Should()
            .Equal((null, "NUEVO"), ("NUEVO", "PRECALIFICADO"));
        filas.Should().HaveCount(3);
    }

    [Theory]
    [InlineData("ms99.desconocido", "{}")]
    [InlineData("ms04.identidad-validada", "{ esto no es JSON")]
    public async Task Una_clave_desconocida_o_un_JSON_ilegible_van_a_fallidos(string clave, string cuerpo)
    {
        var id = Guid.NewGuid().ToString();

        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                clave,
                mandatory: true,
                new BasicProperties { MessageId = id },
                Encoding.UTF8.GetBytes(cuerpo),
                Cancelacion
            )
        );

        string? fallido = null;
        await EsperarAsync(async () =>
        {
            await ConCanalAsync(async canal =>
                fallido = (await canal.BasicGetAsync("july.fallidos", autoAck: true))?.BasicProperties.MessageId
            );
            return fallido == id;
        });
    }

    [Theory]
    [InlineData("UPDATE \"MS14\".\"EVENTO\" SET VALOR_NUEVO = 'otro'")]
    [InlineData("DELETE FROM \"MS14\".\"EVENTO\"")]
    [InlineData("TRUNCATE TABLE \"MS14\".\"EVENTO\"")]
    public async Task C2_Oracle_solo_deja_insertar(string sentencia)
    {
        await GuardarAsync(new IdentidadValidada(Guid.NewGuid()));
        var antes = await ConsultarAsync(c => c.Eventos.CountAsync(Cancelacion));

        var ejecutar = () => EjecutarAsync(sentencia);

        (await ejecutar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain("solo inserción");
        (await ConsultarAsync(c => c.Eventos.CountAsync(Cancelacion))).Should().Be(antes);
    }

    [Fact]
    public async Task C2_alterar_una_fila_lo_detecta_la_verificacion()
    {
        var prospecto = Guid.NewGuid();
        await GuardarAsync(new IdentidadValidada(prospecto));
        var fila = await ConsultarAsync(c => c.Eventos.SingleAsync(e => e.IdEntidad == prospecto, Cancelacion));

        // Solo quien puede desactivar el trigger logra tocarla; luego se restaura para las demás pruebas.
        await CambiarAsync("ADULTERADO");
        var alterada = await VerificarAsync();
        await CambiarAsync(fila.ValorNuevo!);

        (alterada.Integra, alterada.Secuencia, alterada.Problema)
            .Should()
            .Be((false, fila.Secuencia, EventoBitacora.HuellaAlterada));
        (await VerificarAsync()).Integra.Should().BeTrue();

        async Task CambiarAsync(string valor)
        {
            await EjecutarAsync("ALTER TRIGGER \"MS14\".\"TG_EVENTO_INALTERABLE\" DISABLE");
            await EjecutarAsync(
                $"UPDATE \"MS14\".\"EVENTO\" SET VALOR_NUEVO = '{valor}' WHERE SECUENCIA = {fila.Secuencia}"
            );
            await EjecutarAsync("ALTER TRIGGER \"MS14\".\"TG_EVENTO_INALTERABLE\" ENABLE");
        }
    }

    [Fact]
    public async Task C2_veinte_eventos_a_la_vez_dan_una_cadena_sin_huecos_ni_bifurcaciones()
    {
        var lead = Guid.NewGuid();

        // El mismo vínculo en todos: ninguno choca.
        await Task.WhenAll(
            Enumerable
                .Range(0, 20)
                .Select(_ =>
                    Task.Run(
                        () => GuardarAsync(new LeadRegistrado(lead, lead, lead, "MICRO", EstadoLead.Nuevo)),
                        Cancelacion
                    )
                )
        );

        var secuencias = await ConsultarAsync(c =>
            c.Eventos.OrderBy(e => e.Secuencia).Select(e => e.Secuencia).ToListAsync(Cancelacion)
        );
        secuencias.Should().Equal(Enumerable.Range(1, secuencias.Count).Select(i => (long)i));
        (await VerificarAsync()).Integra.Should().BeTrue();
        (await ConsultarAsync(c => c.Vinculos.CountAsync(v => v.IdPadre == lead, Cancelacion))).Should().Be(2);
    }

    private static Data.BitacoraRepositorio Repositorio(AuditoriaDbContext contexto) => new(contexto);

    private static async Task EsperarAsync(Func<Task<bool>> condicion)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (!await condicion())
        {
            DateTime.UtcNow.Should().BeBefore(limite, "la condición esperada no se cumplió a tiempo");
            await Task.Delay(100, Cancelacion);
        }
    }

    private async Task GuardarAsync(IntegrationEvent evento)
    {
        var traducido = Datos.Traducido(evento);
        await ConsultarAsync(async c =>
        {
            Repositorio(c)
                .Agregar(
                    traducido.Anotaciones.Select(a => EventoBitacora.Anotar(a, traducido.OcurridoEn)),
                    traducido.Vinculos
                );
            return await c.SaveChangesAsync(Cancelacion);
        });
    }

    private Task<Dtos.V1.VerificacionDto> VerificarAsync() =>
        ConsultarAsync(async c =>
            (await new VerificarCadenaManejador(Repositorio(c)).HandleAsync(new(), Cancelacion)).Valor
        );

    private Task<int> EjecutarAsync(string sentencia) =>
        ConsultarAsync(c => c.Database.ExecuteSqlRawAsync(sentencia, Cancelacion));

    private async Task<T> ConsultarAsync<T>(Func<AuditoriaDbContext, Task<T>> consulta)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<AuditoriaDbContext>());
    }

    private Task ProcesadosAsync(IReadOnlyList<IntegrationEvent> eventos) =>
        EsperarAsync(async () =>
        {
            foreach (var evento in eventos)
            {
                if (!await ConsultarAsync(c => c.Inbox.AnyAsync(m => m.EventoId == evento.Id, Cancelacion)))
                {
                    return false;
                }
            }

            return true;
        });

    private Task PublicarAsync(IntegrationEvent evento) =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync("july.eventos", evento.ClaveEnrutamiento, Datos.Cable(evento), Cancelacion)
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
}
