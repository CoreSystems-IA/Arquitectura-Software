using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AceptarDerivacion.V1;
using July.Services.Conversaciones.Features.AprobarCambio.V1;
using July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;
using July.Services.Conversaciones.Features.ProponerCambio.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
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

namespace July.Services.Conversaciones.IntegrationTests;

/// <summary>MS-02 tal como lo compone <c>AddConversacion</c>, con Oracle y RabbitMQ reales y dobles HTTP.</summary>
public sealed class ConversacionIntegracionTests(OracleFixture oracle, RabbitMqFixture rabbitmq) : IAsyncLifetime
{
    private const string ColaEntrada = "ms02-conversacion.ms01.mensaje-recibido";
    private const string Numero = "PJL-ABCD2345";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] ColasDePrueba = ["fallidos", "prueba.salida", "prueba.eventos"];
    private static string? _cadena;

    private readonly ServiciosHttp _http = new();
    private IHost _host = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms02");
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(_http);
        builder.Configuration.AddInMemoryCollection(Datos.Cifrado());
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms02"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms02-conversacion",
                ["RabbitMq:IntervaloOutbox"] = "00:00:00.200",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms02-conversacion",
            }
        );
        builder.AddConversacion();
        builder.Services.ConfigureHttpClientDefaults(h => h.ConfigurePrimaryHttpMessageHandler(() => _http.Nuevo()));
        _host = builder.Build();
        await _host.Services.MigrarAsync<ConversacionDbContext>(Cancelacion);

        await rabbitmq.ControlarAsync(
            "set_policy",
            "--apply-to",
            "queues",
            "fallidos",
            "^ms02-conversacion\\.",
            "{\"dead-letter-exchange\":\"july.fallidos\"}"
        );
        await ConCanalAsync(async canal =>
        {
            await canal.ExchangeDeclareAsync("july.eventos", ExchangeType.Topic, durable: true);
            await canal.ExchangeDeclareAsync("july.fallidos", ExchangeType.Fanout, durable: true);
            await EscucharAsync(canal, "fallidos", "july.fallidos", string.Empty);
            await EscucharAsync(canal, "prueba.salida", "july.eventos", "ms01.enviar-mensaje");
            await EscucharAsync(canal, "prueba.eventos", "july.eventos", "ms02.*");
        });
        await LimpiarAsync();
        await _host.StartAsync(Cancelacion);
        await EsperarAsync(async () =>
        {
            var listos = 0;
            await ConCanalAsync(async canal =>
            {
                try
                {
                    listos = (int)(await canal.QueueDeclarePassiveAsync(ColaEntrada)).ConsumerCount;
                    await canal.QueueDeclarePassiveAsync("ms02-conversacion.ms12.asignacion-aceptada");
                }
                catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
                {
                    listos = 0;
                }
            });
            return listos > 0;
        });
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
        var contexto = alcance.ServiceProvider.GetRequiredService<ConversacionDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task La_conversacion_y_su_historial_van_y_vuelven()
    {
        var c = Conversacion.Abrir(Guid.NewGuid(), TipoCanal.Web, new byte[32], DateTimeOffset.UtcNow);
        c.EtiquetarOrigen("verano", "VERANO");
        c.RegistrarMensaje(
            Mensaje.Crear(
                Emisor.Prospecto,
                TipoMensaje.Audio,
                string.Empty,
                DateTimeOffset.UtcNow,
                ["ñandú", "dos"],
                ["media-1"],
                Guid.NewGuid().ToString("N")
            )
        );
        c.ProponerLinea("MICRO", new string('ñ', Conversacion.LargoNecesidad));
        c.MostrarAviso("v1");
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });

        await ConRepositorioAsync(async r =>
        {
            var leida = await r.ObtenerConHistorialAsync(c.IdConversacion, Cancelacion);
            leida
                .Should()
                .BeEquivalentTo(c, o =>
                    o.Using<DateTimeOffset>(x =>
                            x.Subject.Should().BeCloseTo(x.Expectation, TimeSpan.FromMicroseconds(1))
                        )
                        .WhenTypeIs<DateTimeOffset>()
                );
            (await r.ObtenerAsync(Guid.NewGuid(), Cancelacion)).Should().BeNull();
            (await r.BuscarAbiertaAsync(c.IdProspecto, TipoCanal.Web, Cancelacion))!
                .IdConversacion.Should()
                .Be(c.IdConversacion);
            (await r.BuscarAbiertaAsync(c.IdProspecto, TipoCanal.Whatsapp, Cancelacion)).Should().BeNull();
            (await r.ExisteMensajeAsync(c.Historial[0].IdExterno!, Cancelacion)).Should().BeTrue();
        });
    }

    [Fact]
    public async Task No_caben_dos_conversaciones_abiertas_ni_dos_mensajes_con_el_mismo_id_externo()
    {
        var primera = await SembrarAsync(Pasos.Menu);
        var externo = primera.Historial[0].IdExterno!;

        await ConRepositorioAsync(async r =>
        {
            r.Agregar(Nueva(primera.IdProspecto, Guid.NewGuid().ToString("N")));
            (await r.GuardarAsync(Cancelacion)).Should().BeFalse();
            r.Agregar(Nueva(Guid.NewGuid(), externo));
            (await r.GuardarAsync(Cancelacion)).Should().BeFalse();
        });

        await ActualizarAsync(primera.IdConversacion, "ESTADO = 'CERRADA'");
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(Nueva(primera.IdProspecto, Guid.NewGuid().ToString("N")));
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
    }

    [Theory]
    [InlineData("ESTADO = 'DERIVADA'", "CK_CONVERSACION_DERIVADA")]
    [InlineData("ESTADO = 'OTRO'", "CK_CONVERSACION_ESTADO")]
    [InlineData("TOKEN_SESION_HASH = HEXTORAW('AA')", "CK_CONVERSACION_TOKEN")]
    [InlineData("CAMPANA_CODIGO = 'X'", "CK_CONVERSACION_CAMPANA")]
    public async Task Las_restricciones_de_DAT_02_se_aplican(string cambio, string restriccion)
    {
        var c = await SembrarAsync(Pasos.Menu);

        var actualizar = () => ActualizarAsync(c.IdConversacion, cambio);

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task Publicar_deja_una_sola_vigente_y_rechaza_una_version_repetida()
    {
        var clave = Guid.NewGuid().ToString("N");
        PlantillaMensaje Version(string v) =>
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, $"texto {v}", v, clave, "a", "b");

        (await PublicarAsync(Version("v1"))).Should().BeTrue();
        (await PublicarAsync(Version("v2"))).Should().BeTrue();
        (await PublicarAsync(Version("v1"))).Should().BeFalse();

        var vigentes = await VigentesAsync();
        var propia = vigentes.Where(p => p.Clave == clave).Should().ContainSingle().Which;
        propia.Version.Should().Be("v2");
        propia.Opciones.Select(o => o.Texto).Should().Equal("a", "b");
    }

    [Fact]
    public async Task Aprobar_conserva_la_version_anterior_y_deja_el_evento_en_el_outbox()
    {
        var clave = ClaveNueva();
        var primera = await ProponerAsync(clave, "16");

        (await ParametrosAsync(r => r.BuscarVigenteAsync(clave, Cancelacion))).Should().BeNull();
        (await AprobarAsync(primera.IdParametro)).Exito.Should().BeTrue();
        var segunda = await ProponerAsync(clave, "15.60");
        (await ParametrosAsync(r => r.BuscarVigenteAsync(clave, Cancelacion)))!.Valor.Should().Be("16");
        var aprobada = await AprobarAsync(segunda.IdParametro);
        (await AprobarAsync(segunda.IdParametro, aprobada.Valor.AprobadoPor)).Exito.Should().BeTrue();

        var filas = await FilasAsync(clave);
        filas.Select(p => (p.Version, p.Valor, p.Vigente)).Should().Equal(("v1", "16", false), ("v2", "15.60", true));
        filas.Should().OnlyContain(p => p.AprobadoPor != null);
        (await ParametrosAsync(r => r.VigentesAsync(Cancelacion))).Should().ContainSingle(p => p.Clave == clave);
        (await EventosAsync(primera.IdParametro)).Should().Be(1);
        (await EventosAsync(segunda.IdParametro)).Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Entre_aprobar_y_rechazar_gana_el_primero_y_el_otro_no_deja_rastro(bool ganaRechazo)
    {
        var clave = ClaveNueva();
        var propuesta = await ProponerAsync(clave, "16");
        await using var uno = _host.Services.CreateAsyncScope();
        await using var otro = _host.Services.CreateAsyncScope();
        var aprueba = uno.ServiceProvider.GetRequiredService<IParametroRepositorio>();
        var rechaza = otro.ServiceProvider.GetRequiredService<IParametroRepositorio>();
        var a = (await aprueba.ObtenerAsync(propuesta.IdParametro, Cancelacion))!;
        var r = (await rechaza.ObtenerAsync(propuesta.IdParametro, Cancelacion))!;
        a.Publicar(Guid.NewGuid());
        var perdedor = ganaRechazo ? uno : otro;
        await perdedor
            .ServiceProvider.GetRequiredService<IEventPublisher>()
            .PublishAsync(
                new ValorPublicado(propuesta.IdParametro, clave, "16", "v1", Guid.NewGuid(), Guid.NewGuid()),
                Cancelacion
            );

        if (ganaRechazo)
        {
            (await rechaza.DescartarAsync(r, Cancelacion)).Should().BeTrue();
            (await aprueba.PublicarAsync(a, Cancelacion)).Should().BeFalse();
        }
        else
        {
            (await aprueba.PublicarAsync(a, Cancelacion)).Should().BeTrue();
            (await rechaza.DescartarAsync(r, Cancelacion)).Should().BeFalse();
        }

        (await FilasAsync(clave)).Should().HaveCount(ganaRechazo ? 0 : 1);
        (await EventosAsync(propuesta.IdParametro)).Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dos_aprobaciones_simultaneas_de_una_clave_dejan_una_sola_vigente(bool conAnterior)
    {
        var clave = ClaveNueva();
        if (conAnterior)
        {
            await AprobarAsync((await ProponerAsync(clave, "17")).IdParametro);
        }

        var una = await ProponerAsync(clave, "16");
        var otra = await ProponerAsync(clave, "15");

        var resultados = await Task.WhenAll(
            Task.Run(() => AprobarAsync(una.IdParametro), Cancelacion),
            Task.Run(() => AprobarAsync(otra.IdParametro), Cancelacion)
        );

        resultados.Should().Contain(r => r.Exito);
        resultados.Where(r => !r.Exito).Should().OnlyContain(r => r.Error.Codigo == "MS02.PARAMETRO_CAMBIO");
        (await FilasAsync(clave)).Should().ContainSingle(p => p.Vigente);
        (await EventosAsync(una.IdParametro) + await EventosAsync(otra.IdParametro))
            .Should()
            .Be(resultados.Count(r => r.Exito));
    }

    [Fact]
    public async Task Dos_propuestas_simultaneas_de_una_clave_toman_versiones_distintas()
    {
        var clave = ClaveNueva();

        await Task.WhenAll(
            Task.Run(() => ProponerAsync(clave, "16"), Cancelacion),
            Task.Run(() => ProponerAsync(clave, "15"), Cancelacion)
        );

        var filas = await FilasAsync(clave);
        filas.Select(p => p.Version).Should().Equal("v1", "v2");
        (await ParametrosAsync(r => r.PendientesAsync(clave, Cancelacion))).Should().HaveCount(2);
        (await ParametrosAsync(r => r.VersionesAsync(clave, Cancelacion))).Should().BeEquivalentTo("v1", "v2");
    }

    [Fact]
    public async Task Las_restricciones_de_parametro_de_DAT_02_se_aplican()
    {
        var clave = ClaveNueva();
        await AprobarAsync((await ProponerAsync(clave, "16")).IdParametro);
        var pendiente = await ProponerAsync(clave, "15");

        foreach (
            var (cambio, restriccion) in new[]
            {
                ("VIGENTE = 1", "CK_PARAMETRO_APROBADO"),
                ("APROBADO_POR = PUBLICADO_POR", "CK_PARAMETRO_DOS_PERSONAS"),
                ("VIGENTE = 1, APROBADO_POR = SYS_GUID()", "UX_PARAMETRO_VIGENTE"),
                ("VERSION = 'v1'", "UQ_PARAMETRO_VERSION"),
            }
        )
        {
            var actualizar = () => ActualizarAsync(pendiente.IdParametro, cambio, "PARAMETRO");

            (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
        }
    }

    [Fact]
    public async Task Del_saludo_al_numero_de_seguimiento_y_un_reintento_no_duplica()
    {
        await PublicarGuionAsync();
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        MensajeRecibido Entrada(string texto) =>
            Datos.Recibido(texto) with
            {
                TelefonoCifrado = Datos.TelefonoCifrado(telefono),
            };

        var saludo = Entrada("hola");
        await PublicarEventoAsync(saludo);
        (await SalidaAsync()).Opciones.Should().Equal("Acepto", "No acepto");
        await PublicarEventoAsync(Entrada("Acepto"));
        (await SalidaAsync()).Contenido.Should().Be(Datos.Menu);
        _http.FallosDeLeads = 1;
        await PublicarEventoAsync(Entrada("texto reservado del prospecto"));
        (await SalidaAsync()).Opciones.Should().Contain("Microcrédito");
        var eleccion = Entrada("Microcrédito");
        await PublicarEventoAsync(eleccion);
        var respuesta = await SalidaAsync();
        // Otra copia del mismo evento y el mismo mensaje del canal con otro evento.
        await PublicarEventoAsync(eleccion);
        await PublicarEventoAsync(eleccion with { Id = Guid.CreateVersion7() });
        await EsperarAsync(ColaVaciaAsync);
        await Task.Delay(TimeSpan.FromSeconds(1), Cancelacion);

        respuesta.Contenido.Should().Contain(Numero);
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        (await RecibirAsync("fallidos")).Should().BeNull();
        var (conversacion, mensajes) = await ConsultarAsync(async db =>
        {
            var c = await db
                .Conversaciones.Include(x => x.Historial)
                .SingleAsync(x => x.Historial.Any(m => m.IdExterno == saludo.IdExterno), Cancelacion);
            return (c, c.Historial.Count);
        });
        (await RecibirAsync("prueba.eventos")).Should().Contain(conversacion.IdConversacion.ToString());
        conversacion.NumeroSeguimiento.Should().Be(Numero);
        conversacion.UltimoPaso.Should().Be(Pasos.Registrado);
        mensajes.Should().Be(8);

        // Lo que sale de MS-02 hacia MS-04: el teléfono solo en el alta.
        _http.Peticiones.Should().Contain(p => p.Ruta == "/v1/prospectos" && p.Cuerpo.Contains(telefono));
        _http.Peticiones.Should().Contain(p => p.Ruta.EndsWith("/consentimiento") && p.Cuerpo.Contains("v1"));
        _http.Peticiones.Should().Contain(p => p.Ruta == "/v1/leads" && p.Cuerpo.Contains("\"linea\":\"MICRO\""));
        var outbox = await ConsultarAsync(db => db.Outbox.Select(m => m.Contenido).ToListAsync(Cancelacion));
        outbox.Should().NotContain(m => m.Contains(telefono) || m.Contains("texto reservado"));
        _http.Registros.Should().NotContain(m => m.Contains(telefono) || m.Contains("texto reservado"));
    }

    [Fact]
    public async Task Dos_aceptaciones_simultaneas_deja_ganar_a_una_sola()
    {
        var c = await SembrarAsync(Pasos.Derivada);
        // Ninguna guarda hasta que las dos hayan leído.
        var ambas = new TaskCompletionSource();
        var leidas = 0;

        async Task<(bool Exito, string Codigo)> AceptarAsync()
        {
            await using var alcance = _host.Services.CreateAsyncScope();
            var repositorio = new EsperaTrasLeer(
                alcance.ServiceProvider.GetRequiredService<IConversacionRepositorio>(),
                () =>
                {
                    if (Interlocked.Increment(ref leidas) == 2)
                    {
                        ambas.SetResult();
                    }

                    return ambas.Task;
                }
            );
            var manejador = new AceptarDerivacionManejador(
                repositorio,
                alcance.ServiceProvider.GetRequiredService<IEventPublisher>()
            );
            var resultado = await manejador.HandleAsync(new(c.IdConversacion, Guid.NewGuid()), Cancelacion);
            return (resultado.Exito, resultado.Error.Codigo);
        }

        var resultados = await Task.WhenAll(AceptarAsync(), AceptarAsync());

        resultados.Count(r => r.Exito).Should().Be(1);
        resultados.Single(r => !r.Exito).Codigo.Should().Be("MS02.CONVERSACION_CAMBIO");
    }

    [Fact]
    public async Task Dos_envios_simultaneos_del_mismo_mensaje_dejan_una_fila_y_un_evento()
    {
        var asesor = Guid.NewGuid();
        var c = Nueva(Guid.NewGuid(), Guid.NewGuid().ToString("N"));
        c.Traspasar(asesor);
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        var id = Guid.NewGuid();
        // Ninguna guarda hasta que las dos hayan visto que el mensaje no existe.
        var ambas = new TaskCompletionSource();
        var leidas = 0;

        async Task<Guid> EnviarAsync()
        {
            await using var alcance = _host.Services.CreateAsyncScope();
            var repositorio = new EsperaTrasLeer(
                alcance.ServiceProvider.GetRequiredService<IConversacionRepositorio>(),
                () =>
                {
                    if (Interlocked.Increment(ref leidas) == 2)
                    {
                        ambas.SetResult();
                    }

                    return ambas.Task;
                }
            );
            var manejador = new EnviarMensajeAsesorManejador(
                repositorio,
                alcance.ServiceProvider.GetRequiredService<Salida>()
            );
            var resultado = await manejador.HandleAsync(new(c.IdConversacion, asesor, id, "hola"), Cancelacion);
            return resultado.Valor.IdMensaje;
        }

        var ids = await Task.WhenAll(EnviarAsync(), EnviarAsync());

        ids.Should().Equal(id, id);
        (await ConsultarAsync(db => db.Mensajes.CountAsync(m => m.IdMensaje == id, Cancelacion))).Should().Be(1);
        var outbox = await ConsultarAsync(db => db.Outbox.Select(m => m.Contenido).ToListAsync(Cancelacion));
        outbox.Should().ContainSingle(m => m.Contains(id.ToString()));
    }

    [Fact]
    public async Task La_asignacion_aceptada_traspasa_avisa_por_WhatsApp_y_una_inexistente_va_a_fallidos()
    {
        var c = await SembrarAsync(Pasos.Registrado);
        var evento = new AsignacionAceptada(Guid.NewGuid(), c.IdConversacion, Guid.NewGuid());

        await PublicarEventoAsync(evento);
        var salida = await SalidaAsync();
        await PublicarEventoAsync(evento with { Id = Guid.CreateVersion7() });
        await PublicarEventoAsync(new AsignacionAceptada(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        salida.IdConversacion.Should().Be(c.IdConversacion);
        Datos.Cifrador.Descifrar(Convert.FromBase64String(salida.TelefonoCifrado!)).Should().Be(Datos.Telefono);
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        var leida = await ConsultarAsync(db =>
            db.Conversaciones.SingleAsync(x => x.IdConversacion == c.IdConversacion, Cancelacion)
        );
        leida.Estado.Should().Be(EstadoConversacion.Derivada);
        leida.IdAsesorAsignado.Should().Be(evento.IdAsesor);
    }

    private static Conversacion Nueva(Guid prospecto, string idExterno)
    {
        var c = Conversacion.Abrir(prospecto, TipoCanal.Whatsapp, null, DateTimeOffset.UtcNow);
        c.RegistrarMensaje(
            Mensaje.Crear(Emisor.Prospecto, TipoMensaje.Texto, "hola", DateTimeOffset.UtcNow, idExterno: idExterno)
        );
        return c;
    }

    private static string ClaveNueva() => "c" + Guid.NewGuid().ToString("N");

    private static async Task EscucharAsync(IChannel canal, string cola, string exchange, string clave)
    {
        await canal.QueueDeclareAsync(cola, durable: true, exclusive: false, autoDelete: false);
        await canal.QueueBindAsync(cola, exchange, clave);
    }

    private static async Task EsperarAsync(Func<Task<bool>> listo)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (!await listo())
        {
            DateTime.UtcNow.Should().BeBefore(limite);
            await Task.Delay(100, Cancelacion);
        }
    }

    private static async Task ActualizarAsync(Guid id, string cambio, string tabla = "CONVERSACION")
    {
        await using var conexion = new OracleConnection(_cadena);
        await conexion.OpenAsync(Cancelacion);
#pragma warning disable CA2100 // El cambio es una constante de la prueba.
        await using var comando = new OracleCommand($"UPDATE {tabla} SET {cambio} WHERE ID_{tabla} = :id", conexion);
#pragma warning restore CA2100
        comando.Parameters.Add("id", OracleDbType.Raw).Value = id.ToByteArray();
        (await comando.ExecuteNonQueryAsync(Cancelacion)).Should().Be(1);
    }

    private Task LimpiarAsync() =>
        ConCanalAsync(async canal =>
        {
            foreach (var cola in ColasDePrueba)
            {
                await canal.QueuePurgeAsync(cola);
            }
        });

    private async Task<bool> ColaVaciaAsync()
    {
        var vacia = false;
        await ConCanalAsync(async canal =>
            vacia = (await canal.QueueDeclarePassiveAsync(ColaEntrada)).MessageCount == 0
        );
        return vacia;
    }

    private async Task ConCanalAsync(Func<IChannel, Task> accion)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await accion(canal);
    }

    private async Task<string?> RecibirAsync(string cola)
    {
        string? cuerpo = null;
        await ConCanalAsync(async canal =>
        {
            var mensaje = await canal.BasicGetAsync(cola, autoAck: true);
            cuerpo = mensaje is null ? null : Encoding.UTF8.GetString(mensaje.Body.Span);
        });
        return cuerpo;
    }

    private async Task<EnviarMensaje> SalidaAsync()
    {
        string? cuerpo = null;
        await EsperarAsync(async () => (cuerpo = await RecibirAsync("prueba.salida")) is not null);
        return JsonSerializer.Deserialize<EnviarMensaje>(cuerpo!, Json)!;
    }

    private Task PublicarEventoAsync<T>(T evento)
        where T : IntegrationEvent =>
        ConCanalAsync(async canal =>
            await canal.BasicPublishAsync(
                "july.eventos",
                evento.ClaveEnrutamiento,
                mandatory: false,
                new BasicProperties { MessageId = evento.Id.ToString() },
                JsonSerializer.SerializeToUtf8Bytes(evento, Json)
            )
        );

    private async Task PublicarGuionAsync()
    {
        foreach (var plantilla in Datos.Obligatorias())
        {
            await PublicarAsync(plantilla);
        }
    }

    private async Task<bool> PublicarAsync(PlantillaMensaje plantilla)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await alcance
            .ServiceProvider.GetRequiredService<IPlantillaRepositorio>()
            .PublicarAsync(plantilla, Cancelacion);
    }

    private async Task<IReadOnlyList<PlantillaMensaje>> VigentesAsync()
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<IPlantillaRepositorio>().VigentesAsync(Cancelacion);
    }

    private async Task ConRepositorioAsync(Func<IConversacionRepositorio, Task> accion)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        await accion(alcance.ServiceProvider.GetRequiredService<IConversacionRepositorio>());
    }

    private async Task<T> ConsultarAsync<T>(Func<ConversacionDbContext, Task<T>> consulta)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<ConversacionDbContext>());
    }

    private async Task<ParametroDto> ProponerAsync(string clave, string valor)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var resultado = await alcance
            .ServiceProvider.GetRequiredService<ICommandHandler<ProponerCambioComando, ParametroDto>>()
            .HandleAsync(new(new(Guid.NewGuid(), clave, valor), Guid.NewGuid()), Cancelacion);
        return resultado.Valor;
    }

    private async Task<Result<ParametroDto>> AprobarAsync(Guid id, Guid? aprobador = null)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await alcance
            .ServiceProvider.GetRequiredService<ICommandHandler<AprobarCambioComando, ParametroDto>>()
            .HandleAsync(new(id, aprobador ?? Guid.NewGuid()), Cancelacion);
    }

    private async Task<T> ParametrosAsync<T>(Func<IParametroRepositorio, Task<T>> consulta)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<IParametroRepositorio>());
    }

    private Task<List<Parametro>> FilasAsync(string clave) =>
        ConsultarAsync(c =>
            c.Parametros.AsNoTracking().Where(p => p.Clave == clave).OrderBy(p => p.Version).ToListAsync(Cancelacion)
        );

    /// <summary>Cuántos <c>ValorPublicado</c> de la propuesta quedaron en el outbox.</summary>
    private async Task<int> EventosAsync(Guid idParametro)
    {
        var eventos = await ConsultarAsync(c =>
            c.Outbox.AsNoTracking().Where(m => m.ClaveEnrutamiento == "ms02.valor-publicado").ToListAsync(Cancelacion)
        );
        return eventos.Count(m => m.Contenido.Contains(idParametro.ToString(), StringComparison.Ordinal));
    }

    private async Task<Conversacion> SembrarAsync(string paso)
    {
        var c = Nueva(Guid.NewGuid(), Guid.NewGuid().ToString("N"));
        c.GuardarAvance(paso);
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        return c;
    }

    private sealed class EsperaTrasLeer(IConversacionRepositorio real, Func<Task> esperar) : IConversacionRepositorio
    {
        public Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion) =>
            real.ObtenerAsync(idConversacion, cancelacion);

        public async Task<Conversacion?> ObtenerConHistorialAsync(Guid idConversacion, CancellationToken cancelacion)
        {
            var leida = await real.ObtenerConHistorialAsync(idConversacion, cancelacion);
            await esperar();
            return leida;
        }

        public Task<Conversacion?> BuscarAbiertaAsync(
            Guid idProspecto,
            TipoCanal canal,
            CancellationToken cancelacion
        ) => real.BuscarAbiertaAsync(idProspecto, canal, cancelacion);

        public Task<bool> ExisteMensajeAsync(string idExterno, CancellationToken cancelacion) =>
            real.ExisteMensajeAsync(idExterno, cancelacion);

        public async Task<Mensaje?> ObtenerMensajeAsync(Guid idMensaje, CancellationToken cancelacion)
        {
            var leido = await real.ObtenerMensajeAsync(idMensaje, cancelacion);
            if (leido is null)
            {
                await esperar();
            }

            return leido;
        }

        public void Agregar(Conversacion conversacion) => real.Agregar(conversacion);

        public Task<bool> GuardarAsync(CancellationToken cancelacion) => real.GuardarAsync(cancelacion);
    }

    /// <summary>MS-03, MS-04, MS-05 y MS-08 simulados por HTTP, y los registros del host.</summary>
    private sealed class ServiciosHttp : ILoggerProvider, ILogger
    {
        private readonly ConcurrentDictionary<string, Guid> _porTelefono = new();

        public ConcurrentQueue<(string Ruta, string Cuerpo)> Peticiones { get; } = new();

        public ConcurrentQueue<string> Registros { get; } = new();

        public int FallosDeLeads { get; set; }

        public HttpMessageHandler Nuevo() => new Manejador(this);

        /// <summary>Como MS-04: el mismo teléfono es el mismo prospecto.</summary>
        public Guid Prospecto(string cuerpo)
        {
            var alta = JsonDocument.Parse(cuerpo).RootElement;
            return _porTelefono.GetOrAdd(
                alta.GetProperty("telefono").GetString()!,
                alta.GetProperty("idProspecto").GetGuid()
            );
        }

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Registros.Enqueue(formatter(state, exception) + exception);

        public void Dispose()
        {
            // Nada que liberar.
        }

        private sealed class Manejador(ServiciosHttp servicios) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken
            )
            {
                var ruta = request.RequestUri!.AbsolutePath;
                var cuerpo = request.Content is null
                    ? string.Empty
                    : await request.Content.ReadAsStringAsync(cancellationToken);
                servicios.Peticiones.Enqueue((ruta, cuerpo));
                if (ruta == "/v1/leads" && servicios.FallosDeLeads > 0)
                {
                    servicios.FallosDeLeads--;
                    return new(HttpStatusCode.ServiceUnavailable);
                }

                object respuesta = ruta switch
                {
                    "/v1/intenciones" => new { intencion = "DESCONOCIDA" },
                    "/v1/leads" => new
                    {
                        idLead = Guid.NewGuid(),
                        numeroSeguimiento = Numero,
                        estado = "NUEVO",
                    },
                    "/v1/lineas-credito" => new[] { new { codigo = "MICRO", nombre = "Microcrédito" } },
                    "/v1/prospectos" => new { idProspecto = servicios.Prospecto(cuerpo) },
                    _ => new { idProspecto = Guid.NewGuid(), telefono = Datos.Telefono },
                };
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(respuesta) };
            }
        }
    }
}
