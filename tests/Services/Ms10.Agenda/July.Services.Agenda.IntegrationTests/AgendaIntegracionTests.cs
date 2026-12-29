using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Features.ConfirmarCita.V1;
using July.Services.Agenda.Features.PublicarAgencia.V1;
using July.Services.Agenda.Features.PublicarHorarios.V1;
using July.Services.Agenda.Features.ReprogramarCita.V1;
using July.Services.Agenda.Features.ReservarCita.V1;
using July.Services.Agenda.Features.VencerRecordatorio.V1;
using July.Services.Agenda.Models;
using July.Services.Agenda.Shared.Data;
using July.Services.Agenda.Shared.Extensions;
using July.Services.Agenda.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Oracle.ManagedDataAccess.Client;
using RabbitMQ.Client;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(OracleFixture))]
[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Agenda.IntegrationTests;

/// <summary>MS-10 tal como lo compone <c>AddAgenda</c>, con Oracle y RabbitMQ reales.</summary>
public sealed class AgendaIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private static readonly string[] Claves =
    [
        "ms10.cita-reservada",
        "ms10.cita-reprogramada",
        "ms10.cita-confirmada",
        "ms13.enviar-aviso",
    ];

    private static readonly RelojFijo Reloj = new(Datos.Ahora);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string? _cadena;

    private readonly string _agencia = $"A{Guid.NewGuid():N}"[..10].ToUpperInvariant();

    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms10");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms10"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms10-agenda",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms10-agenda",
            }
        );
        builder.Services.AddSingleton<TimeProvider>(Reloj);
        builder.AddAgenda();
        _host = builder.Build();
        await _host.Services.MigrarAsync<AgendaDbContext>(Cancelacion);
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.QueueDeclareAsync("prueba.ms10", durable: true, exclusive: false, autoDelete: false);
            foreach (var clave in Claves)
            {
                await canal.QueueBindAsync("prueba.ms10", "july.eventos", clave);
            }
        });
        await _host.StartAsync(Cancelacion);
        await EnAlcanceAsync(s =>
            new PublicarAgenciaManejador(s.GetRequiredService<IAgenciaRepositorio>()).HandleAsync(
                new(_agencia, _agencia, true),
                Cancelacion
            )
        );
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
        var contexto = alcance.ServiceProvider.GetRequiredService<AgendaDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task C1_a_C3_la_agenda_va_y_vuelve_de_Oracle_y_los_eventos_llegan_a_RabbitMQ()
    {
        await PublicarAsync(Datos.Horario(5), Datos.Horario(6), Datos.Horario(7));
        var id = Guid.NewGuid();

        await ReservarAsync(id, Datos.Horario(5));
        var repetida = await ReservarAsync(id, Datos.Horario(5).ToOffset(TimeSpan.FromHours(-5)));
        (await ReservarAsync(Guid.NewGuid(), Datos.Horario(5))).Error.Codigo.Should().Be("MS10.HORARIO_OCUPADO");
        (await LibresAsync()).Should().Equal(Datos.Horario(6), Datos.Horario(7));
        await ReprogramarAsync(id, Datos.Horario(6));
        (await LibresAsync()).Should().Equal(Datos.Horario(5), Datos.Horario(7));
        var confirmada = await ConfirmarAsync(id);

        repetida.Valor.FechaHora.Should().Be(Datos.Horario(5));
        (confirmada.Valor.Estado, confirmada.Valor.FechaHora).Should().Be((EstadoCita.Confirmada, Datos.Horario(6)));
        await EnAlcanceAsync(async s =>
        {
            var idLead = confirmada.Valor.IdLead;
            (await s.GetRequiredService<ICitaRepositorio>().DeLeadAsync(idLead, Cancelacion))
                .Should()
                .ContainSingle(c => c.IdCita == id);
            var agencias = s.GetRequiredService<IAgenciaRepositorio>();
            (await agencias.ActivasAsync(Cancelacion)).Select(a => a.Codigo).Should().Contain(_agencia);
            (await agencias.LibresAsync(_agencia, Datos.Ahora, Datos.Horario(5), 20, Cancelacion))
                .Should()
                .Equal(Datos.Horario(5));
            (await agencias.LibresAsync(_agencia, Datos.Ahora, null, 1, Cancelacion)).Should().ContainSingle();
            return true;
        });

        var recibidos = new List<string>();
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (recibidos.Count < 6 && DateTime.UtcNow < limite)
        {
            await Task.Delay(500, Cancelacion);
            await ConCanalAsync(async canal =>
            {
                while (await canal.BasicGetAsync("prueba.ms10", autoAck: true) is { } mensaje)
                {
                    var evento = JsonElement.Parse(mensaje.Body.Span);
                    if (evento.GetRawText().Contains(_agencia, StringComparison.Ordinal))
                    {
                        recibidos.Add(mensaje.RoutingKey);
                    }
                }
            });
        }

        // Aviso a la agencia al reservar, confirmar y reprogramar.
        recibidos.Should().BeEquivalentTo([.. Claves, Claves[3], Claves[3]]);
    }

    [Fact]
    public async Task Las_citas_de_un_asesor_salen_de_Oracle()
    {
        await PublicarAsync(Datos.Horario(5));
        var id = Guid.NewGuid();
        await ReservarAsync(id, Datos.Horario(5));
        var asesor = Guid.NewGuid();
        await EnAlcanceAsync(async s =>
        {
            var citas = s.GetRequiredService<ICitaRepositorio>();
            var lead = (await citas.ObtenerAsync(id, Cancelacion))!.IdLead;
            citas.Agregar(Models.AsesorLead.Nuevo(lead, asesor, Datos.Ahora));
            return await citas.GuardarAsync(Cancelacion);
        });

        var suyas = await EnAlcanceAsync(s =>
            s.GetRequiredService<ICitaRepositorio>()
                .DeAsesorAsync(asesor, Datos.Horario(1), Datos.Horario(20), 10, Cancelacion)
        );

        suyas.Should().ContainSingle().Which.IdCita.Should().Be(id);
    }

    [Fact]
    public async Task Dos_publicaciones_simultaneas_con_horarios_en_comun_terminan_bien_sin_perder_ninguno()
    {
        var ambas = new Barrera();
        DateTimeOffset[] unos = [.. Enumerable.Range(5, 6).Select(d => Datos.Horario(d))];
        DateTimeOffset[] otros = [.. Enumerable.Range(8, 6).Select(d => Datos.Horario(d))];

        var resultados = await Task.WhenAll(PublicarAsync(ambas, unos), PublicarAsync(ambas, otros));

        resultados.Should().OnlyContain(r => r.Exito);
        (await LibresAsync()).Should().Equal(Enumerable.Range(5, 9).Select(d => Datos.Horario(d)));
    }

    [Fact]
    public async Task Dos_reservas_simultaneas_del_mismo_horario_una_gana_y_la_otra_es_409()
    {
        await PublicarAsync(Datos.Horario());
        var ambas = new Barrera();
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];

        var resultados = await Task.WhenAll(ids.Select(id => ReservarAsync(id, Datos.Horario(), ambas: ambas)));

        resultados.Should().ContainSingle(r => r.Exito);
        resultados.Single(r => !r.Exito).Error.Codigo.Should().Be("MS10.HORARIO_OCUPADO");
        await EventosAsync(2);
    }

    [Fact]
    public async Task La_misma_reserva_repetida_a_la_vez_devuelve_la_cita_dos_veces()
    {
        await PublicarAsync(Datos.Horario());
        var ambas = new Barrera();
        var (id, lead) = (Guid.NewGuid(), Guid.NewGuid());

        var resultados = await Task.WhenAll(
            ReservarAsync(id, Datos.Horario(), lead, ambas),
            ReservarAsync(id, Datos.Horario(), lead, ambas)
        );

        resultados.Should().OnlyContain(r => r.Exito);
        resultados[0].Valor.Should().Be(resultados[1].Valor);
        await EventosAsync(2);
    }

    [Fact]
    public async Task Dos_reprogramaciones_simultaneas_al_mismo_horario_una_gana_y_la_otra_es_409()
    {
        await PublicarAsync(Datos.Horario(5), Datos.Horario(6), Datos.Horario(7));
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];
        await ReservarAsync(ids[0], Datos.Horario(5));
        await ReservarAsync(ids[1], Datos.Horario(6));
        var ambas = new Barrera();

        var resultados = await Task.WhenAll(ids.Select(id => ReprogramarAsync(id, Datos.Horario(7), ambas)));

        resultados.Should().ContainSingle(r => r.Exito);
        resultados.Single(r => !r.Exito).Error.Codigo.Should().Be("MS10.HORARIO_OCUPADO");
        await EventosAsync(6);
    }

    [Fact]
    public async Task La_misma_reprogramacion_o_confirmacion_a_la_vez_sale_una_sola_vez()
    {
        await PublicarAsync(Datos.Horario(5), Datos.Horario(6));
        var id = Guid.NewGuid();
        await ReservarAsync(id, Datos.Horario(5));
        var alReprogramar = new Barrera();

        var reprogramadas = await Task.WhenAll(
            ReprogramarAsync(id, Datos.Horario(6), alReprogramar),
            ReprogramarAsync(id, Datos.Horario(6), alReprogramar)
        );
        var alConfirmar = new Barrera();
        var confirmadas = await Task.WhenAll(ConfirmarAsync(id, alConfirmar), ConfirmarAsync(id, alConfirmar));

        reprogramadas.Concat(confirmadas).Should().OnlyContain(r => r.Exito);
        // Reservada y reprogramada con su aviso, y confirmada.
        await EventosAsync(6);
    }

    [Fact]
    public async Task Dos_replicas_publican_el_recordatorio_una_sola_vez()
    {
        await PublicarAsync(Datos.Horario(5));
        var id = Guid.NewGuid();
        await ReservarAsync(id, Datos.Horario(5));
        await EnAlcanceAsync(async s =>
        {
            var citas = s.GetRequiredService<ICitaRepositorio>();
            var cita = (await citas.ObtenerAsync(id, Cancelacion))!;
            cita.ProgramarRecordatorio(Datos.Ahora.AddHours(1), Datos.Ahora).Should().BeTrue();
            return await citas.GuardarAsync(Cancelacion);
        });
        var reloj = new RelojFijo(Datos.Ahora.AddHours(2));
        var ambas = new Barrera();
        Task<Result<bool>> VencerAsync() =>
            EnAlcanceAsync(s =>
                new VencerRecordatorioManejador(
                    Citas(s, ambas, alLeer: true),
                    s.GetRequiredService<IEventPublisher>(),
                    reloj,
                    Options.Create(new OpcionesAgenda())
                ).HandleAsync(new(id), Cancelacion)
            );

        (
            await EnAlcanceAsync(s =>
                s.GetRequiredService<ICitaRepositorio>().ConAvisoAsync(reloj.Ahora, 100, Cancelacion)
            )
        )
            .Should()
            .Contain(id);
        var publicados = await Task.WhenAll(VencerAsync(), VencerAsync());

        publicados.Should().ContainSingle(r => r.Valor);
        await EnAlcanceAsync(async s =>
        {
            var contexto = s.GetRequiredService<AgendaDbContext>();
            var contenidos = await contexto
                .Outbox.Where(m => m.ClaveEnrutamiento == RecordatorioVencido.Clave)
                .Select(m => m.Contenido)
                .ToListAsync(Cancelacion);
            contenidos.Should().ContainSingle(c => c.Contains(id.ToString(), StringComparison.Ordinal));
            var romper = () =>
                contexto.Database.ExecuteSqlRawAsync(
                    "UPDATE MS10.CITA SET FECHA_RECORDATORIO = FECHA_HORA WHERE ID_CITA = {0}",
                    [id.ToByteArray()],
                    Cancelacion
                );
            (await romper.Should().ThrowAsync<OracleException>())
                .Which.Message.Should()
                .Contain("CK_CITA_RECORDATORIO");
            return true;
        });
    }

    [Fact]
    public async Task El_lead_cerrado_llega_por_el_broker_y_su_cita_deja_de_recordarse()
    {
        await PublicarAsync(Datos.Horario(8));
        var id = Guid.NewGuid();
        var lead = (await ReservarAsync(id, Datos.Horario(8))).Valor.IdLead;
        await EnAlcanceAsync(async s =>
        {
            var citas = s.GetRequiredService<ICitaRepositorio>();
            var cita = await citas.ObtenerAsync(id, Cancelacion);
            cita!.ProgramarRecordatorio(Datos.Ahora.AddHours(1), Datos.Ahora);
            return await citas.GuardarAsync(Cancelacion);
        });
        var evento = new LeadCerrado(lead, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), EstadoLead.Perdido)
        {
            OcurridoEn = Datos.Ahora,
        };
        await ConCanalAsync(async canal =>
        {
            for (var i = 0; i < 100; i++)
            {
                try
                {
                    var cola = await canal.QueueDeclarePassiveAsync($"ms10-agenda.{LeadCerrado.Clave}");
                    if (cola.ConsumerCount > 0)
                    {
                        break;
                    }
                }
                catch (RabbitMQ.Client.Exceptions.OperationInterruptedException) { }

                await Task.Delay(200, Cancelacion);
            }
        });
        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                evento.ClaveEnrutamiento,
                mandatory: true,
                new BasicProperties { MessageId = evento.Id.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(evento, Json),
                Cancelacion
            )
        );

        DateTimeOffset? cerrado = null;
        for (var i = 0; i < 150 && cerrado is null; i++)
        {
            cerrado = await EnAlcanceAsync(async s =>
                (await s.GetRequiredService<ICitaRepositorio>().AsesorDeAsync(lead, Cancelacion))?.CerradoEn
            );
            await Task.Delay(200, Cancelacion);
        }

        cerrado.Should().Be(Datos.Ahora);
        var (pendiente, deAgencia) = await EnAlcanceAsync(async s =>
        {
            var citas = s.GetRequiredService<ICitaRepositorio>();
            return (
                (await citas.ObtenerAsync(id, Cancelacion))!.ProximoAvisoEn,
                await citas.DeAgenciaAsync(_agencia, Datos.Ahora, Datos.Horario(9), 10, Cancelacion)
            );
        });
        pendiente.Should().BeNull();
        deAgencia.Should().Contain(c => c.IdCita == id);
    }

    [Fact]
    public async Task El_asesor_que_asigna_MS12_llega_por_el_broker()
    {
        var (lead, asesor) = (Guid.NewGuid(), Guid.NewGuid());
        var evento = new AsesorAsignado(lead, asesor, Guid.NewGuid(), Datos.Ahora, Datos.Ahora.AddHours(1));
        await ConCanalAsync(async canal =>
        {
            for (var i = 0; i < 100; i++)
            {
                try
                {
                    var cola = await canal.QueueDeclarePassiveAsync($"ms10-agenda.{AsesorAsignado.Clave}");
                    if (cola.ConsumerCount > 0)
                    {
                        break;
                    }
                }
                catch (RabbitMQ.Client.Exceptions.OperationInterruptedException) { }

                await Task.Delay(200, Cancelacion);
            }
        });
        await ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                evento.ClaveEnrutamiento,
                mandatory: true,
                new BasicProperties { MessageId = evento.Id.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(evento, Json),
                Cancelacion
            )
        );

        Guid? leido = null;
        for (var i = 0; i < 150 && leido is null; i++)
        {
            leido = await EnAlcanceAsync(async s =>
                (await s.GetRequiredService<ICitaRepositorio>().AsesorDeAsync(lead, Cancelacion))?.IdAsesor
            );
            await Task.Delay(200, Cancelacion);
        }

        leido.Should().Be(asesor);
    }

    [Fact]
    public async Task La_base_no_admite_una_cita_sin_horario_publicado_ni_un_estado_desconocido()
    {
        await PublicarAsync(Datos.Horario());
        await EnAlcanceAsync(async s =>
        {
            var citas = s.GetRequiredService<ICitaRepositorio>();
            citas.Agregar(Cita.Reservar(Guid.NewGuid(), Guid.NewGuid(), _agencia, Datos.Horario(6), Datos.Ahora));
            var guardar = () => citas.GuardarAsync(Cancelacion);
            (await guardar.Should().ThrowAsync<DbUpdateException>())
                .Which.InnerException!.Message.Should()
                .Contain("ORA-02291");
            return true;
        });
        var id = Guid.NewGuid();
        await ReservarAsync(id, Datos.Horario());
        await EnAlcanceAsync(async s =>
        {
            var contexto = s.GetRequiredService<AgendaDbContext>();
            var actualizar = () =>
                contexto.Database.ExecuteSqlRawAsync(
                    "UPDATE MS10.CITA SET ESTADO = 'OTRO' WHERE ID_CITA = {0}",
                    [id.ToByteArray()],
                    Cancelacion
                );
            (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain("CK_CITA_ESTADO");
            return true;
        });
    }

    private static ICitaRepositorio Citas(IServiceProvider s, Barrera? ambas, bool alLeer = false)
    {
        var citas = s.GetRequiredService<ICitaRepositorio>();
        return ambas is null ? citas : new ConBarrera(null, citas, ambas, alLeer);
    }

    /// <summary>Eventos de esta agencia en el outbox: los avisos llevan su nombre; los demás, su código.</summary>
    private Task<bool> EventosAsync(int esperados) =>
        EnAlcanceAsync(async s =>
        {
            var contexto = s.GetRequiredService<AgendaDbContext>();
            var outbox = await contexto.Outbox.AsNoTracking().ToListAsync(Cancelacion);
            outbox.Count(m => m.Contenido.Contains(_agencia, StringComparison.Ordinal)).Should().Be(esperados);
            return true;
        });

    private Task<Result<HorariosDto>> PublicarAsync(params DateTimeOffset[] horarios) =>
        EnAlcanceAsync(s =>
            new PublicarHorariosManejador(s.GetRequiredService<IAgenciaRepositorio>(), Reloj).HandleAsync(
                new(_agencia, horarios, Datos.Personal, _agencia),
                Cancelacion
            )
        );

    private Task<Result<HorariosDto>> PublicarAsync(Barrera ambas, DateTimeOffset[] horarios) =>
        EnAlcanceAsync(s =>
            new PublicarHorariosManejador(
                new ConBarrera(s.GetRequiredService<IAgenciaRepositorio>(), null, ambas),
                Reloj
            ).HandleAsync(new(_agencia, horarios, Datos.Personal, _agencia), Cancelacion)
        );

    private Task<Result<CitaDto>> ReservarAsync(
        Guid id,
        DateTimeOffset fecha,
        Guid? lead = null,
        Barrera? ambas = null
    ) =>
        EnAlcanceAsync(s =>
            new ReservarCitaManejador(
                Citas(s, ambas),
                s.GetRequiredService<IAgenciaRepositorio>(),
                s.GetRequiredService<IEventPublisher>(),
                Reloj
            ).HandleAsync(new(id, lead ?? id, _agencia, fecha.ToUniversalTime()), Cancelacion)
        );

    private Task<Result<CitaDto>> ReprogramarAsync(Guid id, DateTimeOffset fecha, Barrera? ambas = null) =>
        EnAlcanceAsync(s =>
            new ReprogramarCitaManejador(
                Citas(s, ambas),
                s.GetRequiredService<IAgenciaRepositorio>(),
                s.GetRequiredService<IEventPublisher>(),
                Reloj
            ).HandleAsync(new(id, fecha), Cancelacion)
        );

    private Task<Result<CitaDto>> ConfirmarAsync(Guid id, Barrera? ambas = null) =>
        EnAlcanceAsync(s =>
            new ConfirmarCitaManejador(
                Citas(s, ambas, alLeer: true),
                s.GetRequiredService<IAgenciaRepositorio>(),
                s.GetRequiredService<IEventPublisher>(),
                Reloj
            ).HandleAsync(new(id), Cancelacion)
        );

    private Task<IReadOnlyList<DateTimeOffset>> LibresAsync() =>
        EnAlcanceAsync(s =>
            s.GetRequiredService<IAgenciaRepositorio>().LibresAsync(_agencia, Datos.Ahora, null, 20, Cancelacion)
        );

    private async Task<T> EnAlcanceAsync<T>(Func<IServiceProvider, Task<T>> accion)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await accion(alcance.ServiceProvider);
    }

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    /// <summary>Hace esperar a las dos primeras lecturas hasta que ambas peticiones hayan leído.</summary>
    private sealed class Barrera
    {
        private readonly TaskCompletionSource _ambas = new();
        private int _llegadas;

        public async Task<T> PasarAsync<T>(Task<T> lectura)
        {
            var leido = await lectura;
            if (Interlocked.Increment(ref _llegadas) >= 2)
            {
                _ambas.TrySetResult();
            }

            await _ambas.Task.WaitAsync(TimeSpan.FromSeconds(30), Cancelacion);
            return leido;
        }
    }

    /// <summary>
    /// Las dos leen antes de que ninguna escriba: los publicados al publicar, el horario libre al reservar o
    /// reprogramar y la cita al confirmar.
    /// </summary>
    private sealed class ConBarrera(
        IAgenciaRepositorio? agencias,
        ICitaRepositorio? citas,
        Barrera ambas,
        bool alLeer = false
    ) : IAgenciaRepositorio, ICitaRepositorio
    {
        Task<Models.Agencia?> IAgenciaRepositorio.ObtenerAsync(string codigo, CancellationToken cancelacion) =>
            agencias!.ObtenerAsync(codigo, cancelacion);

        public Task<IReadOnlyList<Models.Agencia>> ActivasAsync(CancellationToken cancelacion) =>
            agencias!.ActivasAsync(cancelacion);

        public Task<IReadOnlyList<DateTimeOffset>> PublicadosAsync(
            string agencia,
            DateTimeOffset desde,
            DateTimeOffset hasta,
            CancellationToken cancelacion
        ) => ambas.PasarAsync(agencias!.PublicadosAsync(agencia, desde, hasta, cancelacion));

        public Task<IReadOnlyList<DateTimeOffset>> LibresAsync(
            string agencia,
            DateTimeOffset desde,
            DateTimeOffset? hasta,
            int maximo,
            CancellationToken cancelacion
        ) => agencias!.LibresAsync(agencia, desde, hasta, maximo, cancelacion);

        public Task<IReadOnlyList<Cita>> DeAgenciaAsync(
            string agencia,
            DateTimeOffset desde,
            DateTimeOffset hasta,
            int maximo,
            CancellationToken cancelacion
        ) => citas!.DeAgenciaAsync(agencia, desde, hasta, maximo, cancelacion);

        public Task<IReadOnlyList<Cita>> DeLeadAsync(Guid idLead, CancellationToken cancelacion) =>
            citas!.DeLeadAsync(idLead, cancelacion);

        public Task<IReadOnlyList<Cita>> DeAsesorAsync(
            Guid idAsesor,
            DateTimeOffset desde,
            DateTimeOffset hasta,
            int maximo,
            CancellationToken cancelacion
        ) => citas!.DeAsesorAsync(idAsesor, desde, hasta, maximo, cancelacion);

        public Task<IReadOnlyList<Guid>> ConAvisoAsync(
            DateTimeOffset ahora,
            int maximo,
            CancellationToken cancelacion
        ) => citas!.ConAvisoAsync(ahora, maximo, cancelacion);

        public Task<AsesorLead?> AsesorDeAsync(Guid idLead, CancellationToken cancelacion) =>
            citas!.AsesorDeAsync(idLead, cancelacion);

        public void Agregar(AsesorLead asesor) => citas!.Agregar(asesor);

        public void Agregar(Models.Agencia agencia) => agencias!.Agregar(agencia);

        public void Agregar(HorarioAgencia horario) => agencias!.Agregar(horario);

        Task<Cita?> ICitaRepositorio.ObtenerAsync(Guid idCita, CancellationToken cancelacion)
        {
            var lectura = citas!.ObtenerAsync(idCita, cancelacion);
            return alLeer ? ambas.PasarAsync(lectura) : lectura;
        }

        public Task<Cita?> EnHorarioAsync(string agencia, DateTimeOffset fechaHora, CancellationToken cancelacion) =>
            ambas.PasarAsync(citas!.EnHorarioAsync(agencia, fechaHora, cancelacion));

        public void Agregar(Cita cita) => citas!.Agregar(cita);

        public Task<bool> GuardarAsync(CancellationToken cancelacion) =>
            citas?.GuardarAsync(cancelacion) ?? agencias!.GuardarAsync(cancelacion);
    }
}
