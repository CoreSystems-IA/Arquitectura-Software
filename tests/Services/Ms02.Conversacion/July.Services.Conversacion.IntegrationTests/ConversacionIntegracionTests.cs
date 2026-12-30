using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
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
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Features.CompletarRetiro.V1;
using July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;
using July.Services.Conversaciones.Features.ProponerCambio.V1;
using July.Services.Conversaciones.Features.VencerPlazo.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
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
    private const string NoPude = "No pude completar tu pedido. Escríbeme de nuevo tu último mensaje en unos minutos.";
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
        // Lo que quede sin publicar saldría en la prueba siguiente, después de purgar las colas.
        await EsperarAsync(async () =>
            await ConsultarAsync(db => db.Outbox.CountAsync(m => m.PublicadoEn == null, CancellationToken.None)) == 0
        );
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
        c.ProponerAgencia("LOJA");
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
    public async Task La_bandeja_del_asesor_sale_de_Oracle()
    {
        var asesor = Guid.NewGuid();
        var c = Conversacion.Abrir(Guid.NewGuid(), TipoCanal.Web, new byte[32], DateTimeOffset.UtcNow);
        c.GuardarAvance(Pasos.Derivada);
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });

        await ConRepositorioAsync(async r =>
            (await r.DeAsesorAsync(asesor, 1000, Cancelacion))
                .Should()
                .Contain(x => x.IdConversacion == c.IdConversacion)
        );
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
    public async Task La_captura_del_flujo_2_no_deja_cedula_ni_telefono_en_claro_y_un_reintento_no_duplica()
    {
        await PublicarGuionAsync();
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        const string Cedula = "1710034065";
        MensajeRecibido Entrada(string texto) =>
            Datos.Recibido(texto) with
            {
                TelefonoCifrado = Datos.TelefonoCifrado(telefono),
            };

        var saludo = Entrada("hola");
        await PublicarEventoAsync(saludo);
        await SalidaAsync();
        foreach (
            var texto in new[]
            {
                "Acepto",
                "un préstamo",
                "Microcrédito",
                "Iniciar mi solicitud",
                "5000",
                "24",
                "mercadería",
                "Ana Prueba",
                Cedula,
                "ana@prueba.ec",
                telefono,
                "1400",
            }
        )
        {
            await PublicarEventoAsync(Entrada(texto));
            await SalidaAsync();
        }

        var guardada = await ConsultarAsync(db =>
            db.Conversaciones.AsNoTracking()
                .SingleAsync(x => x.Historial.Any(m => m.IdExterno == saludo.IdExterno), Cancelacion)
        );
        (guardada.UltimoPaso, guardada.CampoPorCorregir)
            .Should()
            .Be((Pasos.Ingresos, CampoSolicitud.ActividadEconomica));

        // El dato queda en MS-06 pero el resumen falla: el mensaje se vuelve a atender.
        _http.FallosDeResumen = 1;
        await PublicarEventoAsync(Entrada("tienda"));
        var resumen = await SalidaAsync();
        await Task.Delay(TimeSpan.FromSeconds(1), Cancelacion);

        resumen.Opciones.Should().Equal("Todo está correcto", "Corregir un dato");
        resumen.Contenido.Should().Contain("••••••4065").And.Contain($"••••••{telefono[^4..]}");
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        await PublicarEventoAsync(Entrada("Todo está correcto"));
        (await SalidaAsync()).Opciones.Should().Equal("Simular mi crédito");
        (await RecibirAsync("fallidos")).Should().BeNull();

        var mensajes = await ConsultarAsync(db =>
            db.Mensajes.AsNoTracking()
                .Where(m => m.IdConversacion == guardada.IdConversacion)
                .Select(m => m.Contenido)
                .ToListAsync(Cancelacion)
        );
        // 15 del prospecto y 15 de July: el reintento no duplicó ninguno.
        mensajes.Should().HaveCount(30);
        var outbox = await ConsultarAsync(db => db.Outbox.Select(m => m.Contenido).ToListAsync(Cancelacion));
        foreach (var donde in new[] { mensajes.Select(m => m!), outbox, _http.Registros.AsEnumerable() })
        {
            donde.Should().NotContain(t => t.Contains(Cedula) || t.Contains(telefono));
        }

        _http.Peticiones.Should().Contain(p => p.Ruta.EndsWith("/identidad") && p.Cuerpo.Contains(Cedula));
        _http.Peticiones.Should().Contain(p => p.Ruta.EndsWith("/captura"));
        _http.Peticiones.Should().Contain(p => p.Ruta.EndsWith("/confirmacion"));
        _http.Peticiones.Where(p => p.Ruta == "/v1/solicitudes").Should().ContainSingle();
        _http.Peticiones.Count(p => p.Cuerpo.Contains("\"valor\":\"tienda\"")).Should().Be(2);
        _http
            .Peticiones.Where(p => p.Ruta == "/v1/intenciones")
            .Should()
            .NotContain(p => p.Cuerpo.Contains("Ana Prueba") || p.Cuerpo.Contains("1400"));
    }

    [Fact]
    public async Task Si_MS06_no_responde_al_confirmar_July_lo_dice_y_al_repetir_se_completa()
    {
        await PublicarGuionAsync();
        var entrada = await HastaElResumenAsync();
        var altas = _http.Peticiones.Count(p => p.Ruta == "/v1/leads");
        _http.Caida = "/confirmacion";
        var confirmar = entrada("Todo está correcto");

        await PublicarEventoAsync(confirmar);
        var aviso = await SalidaAsync();
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        // La misma entrega otra vez: vuelve a fallidos sin otro aviso.
        await PublicarEventoAsync(confirmar);
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        aviso.Contenido.Should().Be(NoPude);
        aviso.Opciones.Should().Equal("Todo está correcto", "Corregir un dato");

        _http.Caida = null;
        await PublicarEventoAsync(entrada("Todo está correcto"));

        (await SalidaAsync()).Opciones.Should().Equal("Simular mi crédito");
        (await RecibirAsync("fallidos")).Should().BeNull();
        // Repetir no vuelve a registrar el lead ni a iniciar la solicitud.
        _http.Peticiones.Count(p => p.Ruta == "/v1/leads").Should().Be(altas);
        _http.Peticiones.Where(p => p.Ruta == "/v1/solicitudes").Should().ContainSingle();
    }

    [Fact]
    public async Task Si_MS04_no_registra_el_retiro_July_no_lo_da_por_hecho_y_al_volver_queda()
    {
        await PublicarGuionAsync();
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        MensajeRecibido Entrada(string texto) =>
            Datos.Recibido(texto) with
            {
                TelefonoCifrado = Datos.TelefonoCifrado(telefono),
            };
        await PublicarEventoAsync(Entrada("hola"));
        await SalidaAsync();
        await PublicarEventoAsync(Entrada("Acepto"));
        await SalidaAsync();
        _http.Caida = "/consentimiento";

        await PublicarEventoAsync(Entrada("quiero retirar mi consentimiento"));
        var aviso = await SalidaAsync();
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        aviso.Contenido.Should().StartWith("Recibí el retiro");

        _http.Caida = null;
        await PublicarEventoAsync(Entrada("quiero retirar mi consentimiento"));

        (await SalidaAsync()).Contenido.Should().StartWith("Registré el retiro");
    }

    [Fact]
    public async Task Un_retiro_con_MS04_caido_se_guarda_y_se_completa_solo_una_vez()
    {
        await PublicarGuionAsync();
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        MensajeRecibido Entrada(string texto) =>
            Datos.Recibido(texto) with
            {
                TelefonoCifrado = Datos.TelefonoCifrado(telefono),
            };
        await PublicarEventoAsync(Entrada("hola"));
        await SalidaAsync();
        await PublicarEventoAsync(Entrada("Acepto"));
        await SalidaAsync();
        _http.Caida = "/v1/prospectos";

        await PublicarEventoAsync(Entrada("quiero retirar mi consentimiento"));

        (await SalidaAsync()).Contenido.Should().StartWith("Recibí el retiro");
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        var retiro = await ConsultarAsync(db => db.Retiros.AsNoTracking().SingleAsync(Cancelacion));
        retiro.Clave.Should().NotContain(telefono);
        retiro.TelefonoCifrado.Should().NotContain(telefono);

        _http.Caida = null;
        var clave = retiro.Clave;
        // Dos ejecuciones a la vez sobre la misma fila: solo una guarda.
        var resultados = await Task.WhenAll(CompletarAsync(clave), CompletarAsync(clave));

        resultados.Should().ContainSingle(r => r);
        (await SalidaAsync()).Contenido.Should().StartWith("Registré el retiro");
        (await SalidaAsync()).Contenido.Should().Be(Datos.MenuBasico);
        await EsperarAsync(async () =>
            await ConsultarAsync(db => db.Outbox.CountAsync(m => m.PublicadoEn == null, Cancelacion)) == 0
        );
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        (await ConsultarAsync(db => db.Retiros.CountAsync(Cancelacion))).Should().Be(0);
    }

    [Fact]
    public async Task Si_la_conversacion_cambia_mientras_se_anota_el_retiro_se_reintenta_y_se_responde_una_vez()
    {
        await PublicarGuionAsync();
        var huella = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        MensajeRecibido Entrada(string texto) => Datos.Recibido(texto, TipoCanal.Web, huella: huella);
        await PublicarEventoAsync(Entrada("hola"));
        var id = (await SalidaAsync()).IdConversacion;
        await PublicarEventoAsync(Entrada("Acepto"));
        await SalidaAsync();
        var consultas = 0;
        _http.Caida = "/v1/prospectos";
        // MS-03 se consulta entre la lectura y el guardado: otra escritura gana la primera vez.
        _http.AlComprender = async () =>
        {
            if (++consultas == 1)
            {
                await ActualizarAsync(id, "VERSION = VERSION + 1");
            }

            return "RETIRAR_CONSENTIMIENTO";
        };

        await PublicarEventoAsync(Entrada("ya no usen mis datos"));

        (await SalidaAsync()).Contenido.Should().StartWith("Recibí el retiro");
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        await EsperarAsync(async () =>
            await ConsultarAsync(db => db.Outbox.CountAsync(m => m.PublicadoEn == null, Cancelacion)) == 0
        );
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        consultas.Should().Be(2);
        var retiro = await ConsultarAsync(db => db.Retiros.SingleAsync(r => r.Clave == huella, Cancelacion));
        (await ConsultarAsync(db => db.Conversaciones.SingleAsync(c => c.IdConversacion == id, Cancelacion)))
            .UltimoPaso.Should()
            .Be(Pasos.Retirado);
        await ConRepositorioAsync(async r =>
        {
            r.Quitar(retiro);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
    }

    [Fact]
    public async Task El_trabajo_de_retiros_recorre_los_pendientes_de_Oracle()
    {
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(
                RetiroPendiente.Anotar(
                    Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                    TipoCanal.Web,
                    null,
                    DateTimeOffset.UtcNow
                )
            );
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        await using var alcance = _host.Services.CreateAsyncScope();

        var resultado = await alcance
            .ServiceProvider.GetRequiredService<ICommandHandler<CompletarRetirosComando, int>>()
            .HandleAsync(new(), Cancelacion);

        resultado.Valor.Should().Be(1);
        (await ConsultarAsync(db => db.Retiros.CountAsync(Cancelacion))).Should().Be(0);
    }

    [Fact]
    public async Task Sin_MS04_en_el_primer_mensaje_July_responde_sin_crear_la_conversacion()
    {
        await PublicarGuionAsync();
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        var saludo = Datos.Recibido("hola") with { TelefonoCifrado = Datos.TelefonoCifrado(telefono) };
        _http.Caida = "/v1/prospectos";

        await PublicarEventoAsync(saludo);

        (await SalidaAsync()).Contenido.Should().Be(NoPude);
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        (await ExisteAsync(saludo.IdExterno)).Should().BeFalse();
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

    [Fact]
    public async Task El_lead_cerrado_llega_por_el_broker_y_cierra_la_conversacion_que_esperaba_una_cita()
    {
        var c = await SembrarAsync(Pasos.Registrado);
        var idCita = Guid.NewGuid();
        await ConRepositorioAsync(async r =>
        {
            var leida = (await r.ObtenerAsync(c.IdConversacion, Cancelacion))!;
            leida.EsperarConfirmacion(idCita);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        var esperando = await LeerAsync(c);
        (esperando.IdCitaPorConfirmar, esperando.PasoCita).Should().Be((idCita, Pasos.CitaPorConfirmar));
        await EsperarAsync(async () =>
        {
            var listos = 0u;
            try
            {
                await ConCanalAsync(async canal =>
                    listos = (
                        await canal.QueueDeclarePassiveAsync($"ms02-conversacion.{LeadCerrado.Clave}")
                    ).ConsumerCount
                );
            }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException) { }

            return listos > 0;
        });

        await PublicarEventoAsync(
            new LeadCerrado(Guid.NewGuid(), c.IdConversacion, c.IdProspecto, Guid.NewGuid(), EstadoLead.Desembolsado)
        );

        await EsperarAsync(async () => (await LeerAsync(c)).Estado == EstadoConversacion.Cerrada);
        (await LeerAsync(c)).PasoCita.Should().BeNull();
    }

    [Fact]
    public async Task Con_MS10_caido_en_DERIVADA_avisa_una_vez_y_al_repetir_confirma_una_vez()
    {
        var (c, mensaje) = await SembrarConMensajeAsync();
        await ConRepositorioAsync(async r =>
        {
            var leida = (await r.ObtenerAsync(c.IdConversacion, Cancelacion))!;
            leida.Traspasar(Guid.NewGuid());
            leida.EsperarConfirmacion(Guid.NewGuid());
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        var confirmar = mensaje with { Contenido = "Confirmo" };
        _http.Caida = "/confirmacion";

        await PublicarEventoAsync(confirmar);
        var aviso = await SalidaAsync();
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        await PublicarEventoAsync(confirmar);
        await EsperarAsync(async () => await RecibirAsync("fallidos") is not null);
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        aviso.Contenido.Should().Be(NoPude);
        (await LeerAsync(c)).PasoCita.Should().Be(Pasos.CitaPorConfirmar);

        _http.Caida = null;
        var repetido = confirmar with { IdMensaje = Guid.CreateVersion7(), IdExterno = Guid.NewGuid().ToString("N") };
        var antes = _http.Peticiones.Count(p => p.Ruta.EndsWith("/confirmacion", StringComparison.Ordinal));
        await PublicarEventoAsync(repetido);

        (await SalidaAsync()).Contenido.Should().StartWith("Tu asistencia quedó confirmada");
        await PublicarEventoAsync(repetido);
        await EsperarAsync(ColaVaciaAsync);
        _http.Peticiones.Count(p => p.Ruta.EndsWith("/confirmacion", StringComparison.Ordinal)).Should().Be(antes + 1);
        (await RecibirAsync("prueba.salida")).Should().BeNull();
        (await LeerAsync(c)).PasoCita.Should().BeNull();
    }

    [Fact]
    public async Task El_temporizador_de_Quartz_abandona_la_vencida_y_envia_la_retoma()
    {
        await PublicarRetomaAsync();
        var vencida = await SembrarAsync(Pasos.Menu, TimeSpan.FromHours(1));
        var reciente = await SembrarAsync(Pasos.Menu);
        var (retirada, clave) = await SembrarRetiroAsync();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(Datos.Cifrado());
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:ms02"] = _cadena,
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["RabbitMq:Servicio"] = "ms02-conversacion",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
                ["JwtInterno:Audiencia"] = "ms02-conversacion",
            }
        );
        builder.AddConversacion();
        builder.AddConversacionTemporizadores();
        builder.Services.ConfigureHttpClientDefaults(h => h.ConfigurePrimaryHttpMessageHandler(() => _http.Nuevo()));
        using var temporizador = builder.Build();

        await temporizador.StartAsync(Cancelacion);
        await EsperarAsync(async () => (await LeerAsync(vencida)).Estado == EstadoConversacion.Abandonada);
        await EsperarAsync(async () =>
            !await ConsultarAsync(db => db.Retiros.AnyAsync(r => r.Clave == clave, Cancelacion))
        );
        await temporizador.StopAsync(Cancelacion);

        (await LeerAsync(reciente)).Estado.Should().Be(EstadoConversacion.Activa);
        (await SalidasDeAsync(vencida)).Should().ContainSingle(m => m.Contains("Sigamos"));
        (await EventosDeAsync(vencida, "ms02.conversacion-abandonada")).Should().Be(1);
        (await LeerAsync(retirada)).UltimoPaso.Should().Be(Pasos.Retirado);
        (await SalidasDeAsync(retirada)).Should().Contain(m => m.Contains("el retiro de tu consentimiento"));
    }

    [Fact]
    public async Task Las_opciones_ofrecidas_son_las_del_ultimo_texto_de_July_y_no_las_de_la_plantilla()
    {
        var c = Nueva(Guid.NewGuid(), Guid.NewGuid().ToString("N"));
        foreach (
            var (tipo, opcion, minuto) in new[]
            {
                (TipoMensaje.Texto, "vieja", 1),
                (TipoMensaje.Texto, "Agendar una cita", 2),
                (TipoMensaje.Plantilla, "Sí, continuar", 3),
            }
        )
        {
            c.RegistrarMensaje(
                Mensaje.Crear(Emisor.July, tipo, "x", DateTimeOffset.UtcNow.AddMinutes(minuto), [opcion])
            );
        }

        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });

        await ConRepositorioAsync(async r =>
        {
            (await r.OpcionesOfrecidasAsync(c.IdConversacion, Cancelacion)).Should().Equal("Agendar una cita");
            (await r.OpcionesOfrecidasAsync(Guid.NewGuid(), Cancelacion)).Should().BeEmpty();
        });
    }

    [Fact]
    public async Task Si_el_mensaje_llega_mientras_el_trabajo_decide_gana_el_mensaje()
    {
        await PublicarGuionAsync();
        await PublicarRetomaAsync();
        var (c, mensaje) = await SembrarConMensajeAsync();

        var abandonada = await AbandonarAsync(c, async () =>
        {
            await using var otro = _host.Services.CreateAsyncScope();
            await AtenderAsync(otro, mensaje);
            await otro.ServiceProvider.GetRequiredService<ConversacionDbContext>().SaveChangesAsync(Cancelacion);
        });

        abandonada.Should().BeFalse();
        (await LeerAsync(c)).Estado.Should().Be(EstadoConversacion.Activa);
        (await ExisteAsync(mensaje.IdExterno)).Should().BeTrue();
        (await EventosDeAsync(c, "ms02.conversacion-abandonada")).Should().Be(0);
        (await SalidasDeAsync(c)).Should().NotContain(m => m.StartsWith("Sigamos,", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Si_el_trabajo_guarda_primero_el_mensaje_relee_y_retoma()
    {
        await PublicarGuionAsync();
        await PublicarRetomaAsync();
        var (c, mensaje) = await SembrarConMensajeAsync();
        await using (var primero = _host.Services.CreateAsyncScope())
        {
            await AtenderAsync(primero, mensaje);
            (await AbandonarAsync(c)).Should().BeTrue();

            var guardar = () =>
                primero.ServiceProvider.GetRequiredService<ConversacionDbContext>().SaveChangesAsync(Cancelacion);

            await guardar.Should().ThrowAsync<DbUpdateConcurrencyException>();
        }

        // Lo que hace el consumidor: reintenta en un alcance nuevo.
        await using (var reintento = _host.Services.CreateAsyncScope())
        {
            await AtenderAsync(reintento, mensaje);
            await reintento.ServiceProvider.GetRequiredService<ConversacionDbContext>().SaveChangesAsync(Cancelacion);
        }

        (await LeerAsync(c)).Estado.Should().Be(EstadoConversacion.Activa);
        (await ExisteAsync(mensaje.IdExterno)).Should().BeTrue();
        (await EventosDeAsync(c, "ms02.conversacion-abandonada")).Should().Be(1);
        (await EventosDeAsync(c, "ms02.conversacion-retomada")).Should().Be(1);
        (await SalidasDeAsync(c)).Should().ContainSingle(m => m.Contains("Sigamos donde lo dejamos."));
    }

    [Fact]
    public async Task Dos_replicas_a_la_vez_abandonan_una_sola_vez()
    {
        await PublicarRetomaAsync();
        var c = await SembrarAsync(Pasos.Menu);
        var ambas = new TaskCompletionSource();
        var leidas = 0;
        Task Barrera()
        {
            if (Interlocked.Increment(ref leidas) == 2)
            {
                ambas.SetResult();
            }

            return ambas.Task;
        }

        var resultados = await Task.WhenAll(AbandonarAsync(c, Barrera), AbandonarAsync(c, Barrera));

        resultados.Count(r => r).Should().Be(1);
        (await EventosDeAsync(c, "ms02.conversacion-abandonada")).Should().Be(1);
        (await SalidasDeAsync(c)).Should().ContainSingle();
    }

    private static async Task AtenderAsync(AsyncServiceScope alcance, MensajeRecibido mensaje) =>
        (
            await alcance
                .ServiceProvider.GetRequiredService<ICommandHandler<AtenderMensajeComando, bool>>()
                .HandleAsync(new(mensaje), Cancelacion)
        )
            .Valor.Should()
            .BeTrue();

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

    /// <summary>La captura del flujo 2 hasta el resumen; devuelve cómo armar los mensajes siguientes.</summary>
    private async Task<Func<string, MensajeRecibido>> HastaElResumenAsync()
    {
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        MensajeRecibido Entrada(string texto) =>
            Datos.Recibido(texto) with
            {
                TelefonoCifrado = Datos.TelefonoCifrado(telefono),
            };
        foreach (
            var texto in new[]
            {
                "hola",
                "Acepto",
                "un préstamo",
                "Microcrédito",
                "Iniciar mi solicitud",
                "5000",
                "24",
                "mercadería",
                "Ana Prueba",
                "1710034065",
                "ana@prueba.ec",
                telefono,
                "1400",
                "tienda",
            }
        )
        {
            await PublicarEventoAsync(Entrada(texto));
            await SalidaAsync();
        }

        return Entrada;
    }

    private Task<bool> PublicarRetomaAsync() =>
        PublicarAsync(
            Datos.Plantilla(TipoPlantilla.Retoma, "Sigamos, {nombre}. ¿Seguimos?", opciones: "Sí, continuar")
        );

    private async Task<bool> AbandonarAsync(Conversacion c, Func<Task>? trasLeer = null)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        var s = alcance.ServiceProvider;
        var manejador = new AbandonarConversacionManejador(
            new EsperaTrasLeer(s.GetRequiredService<IConversacionRepositorio>(), () => Task.CompletedTask, trasLeer),
            s.GetRequiredService<IPlantillaRepositorio>(),
            s.GetRequiredService<IParametroRepositorio>(),
            s.GetRequiredService<IProspectos>(),
            s.GetRequiredService<Salida>(),
            s.GetRequiredService<IEventPublisher>(),
            s.GetRequiredService<ILogger<AbandonarConversacionManejador>>()
        );
        // El límite en el futuro: la recién sembrada ya cuenta como vencida.
        return (
            await manejador.HandleAsync(new(c.IdConversacion, DateTimeOffset.UtcNow.AddHours(1)), Cancelacion)
        ).Valor;
    }

    private async Task<(Conversacion Conversacion, MensajeRecibido Mensaje)> SembrarConMensajeAsync()
    {
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        Guid prospecto;
        await using (var alcance = _host.Services.CreateAsyncScope())
        {
            var alta = await alcance
                .ServiceProvider.GetRequiredService<IProspectos>()
                .CrearAsync(Guid.NewGuid(), TipoCanal.Whatsapp, telefono, Cancelacion);
            prospecto = alta.IdProspecto;
        }

        var c = await SembrarAsync(Pasos.Menu, prospecto: prospecto);
        return (c, Datos.Recibido("hola") with { TelefonoCifrado = Datos.TelefonoCifrado(telefono) });
    }

    private Task<Conversacion> LeerAsync(Conversacion c) =>
        ConsultarAsync(db =>
            db.Conversaciones.AsNoTracking().SingleAsync(x => x.IdConversacion == c.IdConversacion, Cancelacion)
        );

    private Task<bool> ExisteAsync(string idExterno) =>
        ConsultarAsync(db => db.Mensajes.AnyAsync(m => m.IdExterno == idExterno, Cancelacion));

    private async Task<List<string>> OutboxDeAsync(Conversacion c, string clave)
    {
        var filas = await ConsultarAsync(db =>
            db.Outbox.AsNoTracking().Where(m => m.ClaveEnrutamiento == clave).ToListAsync(Cancelacion)
        );
        return
        [
            .. filas
                .Select(m => JsonDocument.Parse(m.Contenido).RootElement)
                .Where(e => e.GetProperty("idConversacion").GetGuid() == c.IdConversacion)
                .Select(e => e.TryGetProperty("contenido", out var texto) ? texto.GetString()! : string.Empty),
        ];
    }

    private async Task<int> EventosDeAsync(Conversacion c, string clave) => (await OutboxDeAsync(c, clave)).Count;

    private Task<List<string>> SalidasDeAsync(Conversacion c) => OutboxDeAsync(c, EnviarMensaje.Clave);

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

    private async Task<bool> CompletarAsync(string clave)
    {
        await using var alcance = _host.Services.CreateAsyncScope();
        return (
            await alcance
                .ServiceProvider.GetRequiredService<ICommandHandler<CompletarRetiroComando, bool>>()
                .HandleAsync(new(clave), Cancelacion)
        ).Valor;
    }

    /// <summary>Una conversación con aviso y su retiro pendiente; MS-04 ya conoce el teléfono.</summary>
    private async Task<(Conversacion Conversacion, string Clave)> SembrarRetiroAsync()
    {
        await PublicarGuionAsync();
        var telefono = "09" + Random.Shared.Next(10_000_000, 99_999_999);
        var prospecto = Guid.NewGuid();
        _http.Prospecto(JsonSerializer.Serialize(new { idProspecto = prospecto, telefono }, Json));
        var c = Conversacion.Abrir(prospecto, TipoCanal.Whatsapp, null, DateTimeOffset.UtcNow);
        c.MostrarAviso(Datos.VersionAviso);
        c.GuardarAvance(Pasos.Menu);
        var clave = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            r.Agregar(
                RetiroPendiente.Anotar(
                    clave,
                    TipoCanal.Whatsapp,
                    Datos.TelefonoCifrado(telefono),
                    DateTimeOffset.UtcNow
                )
            );
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        return (c, clave);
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

    private async Task<Conversacion> SembrarAsync(string paso, TimeSpan hace = default, Guid? prospecto = null)
    {
        var fecha = DateTimeOffset.UtcNow - hace;
        var c = Conversacion.Abrir(prospecto ?? Guid.NewGuid(), TipoCanal.Whatsapp, null, fecha);
        c.RegistrarMensaje(
            Mensaje.Crear(Emisor.Prospecto, TipoMensaje.Texto, "hola", fecha, idExterno: Guid.NewGuid().ToString("N"))
        );
        c.GuardarAvance(paso);
        await ConRepositorioAsync(async r =>
        {
            r.Agregar(c);
            (await r.GuardarAsync(Cancelacion)).Should().BeTrue();
        });
        return c;
    }

    private sealed class EsperaTrasLeer(
        IConversacionRepositorio real,
        Func<Task> esperar,
        Func<Task>? trasObtener = null
    ) : IConversacionRepositorio
    {
        public Task<Conversacion?> UltimaConAvisoAsync(
            Guid idProspecto,
            TipoCanal canal,
            CancellationToken cancelacion
        ) => real.UltimaConAvisoAsync(idProspecto, canal, cancelacion);

        public Task<RetiroPendiente?> BuscarRetiroAsync(string clave, CancellationToken cancelacion) =>
            real.BuscarRetiroAsync(clave, cancelacion);

        public Task<IReadOnlyList<RetiroPendiente>> RetirosAsync(
            int omitir,
            int cuantos,
            CancellationToken cancelacion
        ) => real.RetirosAsync(omitir, cuantos, cancelacion);

        public void Agregar(RetiroPendiente retiro) => real.Agregar(retiro);

        public void Quitar(RetiroPendiente retiro) => real.Quitar(retiro);

        public async Task<Conversacion?> ObtenerAsync(Guid idConversacion, CancellationToken cancelacion)
        {
            var leida = await real.ObtenerAsync(idConversacion, cancelacion);
            await (trasObtener?.Invoke() ?? Task.CompletedTask);
            return leida;
        }

        public Task<IReadOnlyList<string>> OpcionesOfrecidasAsync(Guid idConversacion, CancellationToken cancelacion) =>
            real.OpcionesOfrecidasAsync(idConversacion, cancelacion);

        public Task<IReadOnlyList<Guid>> VencidasAsync(
            DateTimeOffset limite,
            int omitir,
            int cuantas,
            CancellationToken cancelacion
        ) => real.VencidasAsync(limite, omitir, cuantas, cancelacion);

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

        public Task<IReadOnlyList<Conversacion>> DeAsesorAsync(
            Guid idAsesor,
            int maximo,
            CancellationToken cancelacion
        ) => real.DeAsesorAsync(idAsesor, maximo, cancelacion);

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

    /// <summary>MS-03, MS-04, MS-05, MS-06 y MS-08 simulados por HTTP, y los registros del host.</summary>
    private sealed class ServiciosHttp : ILoggerProvider, ILogger
    {
        private readonly ConcurrentDictionary<string, Guid> _porTelefono = new();

        public ConcurrentQueue<(string Ruta, string Cuerpo)> Peticiones { get; } = new();

        public ConcurrentQueue<string> Registros { get; } = new();

        public int FallosDeLeads { get; set; }

        public int FallosDeResumen { get; set; }

        /// <summary>Sufijo de la ruta que responde 409 mientras esté puesto.</summary>
        public string? Caida { get; set; }

        /// <summary>Lo que responde MS-03; puede hacer algo mientras tanto.</summary>
        public Func<Task<string>>? AlComprender { get; set; }

        public HttpMessageHandler Nuevo() => new Manejador(this);

        /// <summary>Como MS-04: el mismo teléfono es el mismo prospecto.</summary>
        public Guid Prospecto(string cuerpo)
        {
            var alta = JsonDocument.Parse(cuerpo).RootElement;
            var id = alta.GetProperty("idProspecto").GetGuid();

            // En la web no hay teléfono.
            return alta.TryGetProperty("telefono", out var telefono) && telefono.ValueKind == JsonValueKind.String
                ? _porTelefono.GetOrAdd(telefono.GetString()!, id)
                : id;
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

        /// <summary>Lo que guardan MS-04 y MS-06, por su nombre en CLS-01.</summary>
        private ConcurrentDictionary<string, string> Capturado { get; } = new();

        private string? Pendiente() =>
            Enum.GetValues<CampoSolicitud>().Select(c => ValorCls.De(c)).FirstOrDefault(c => !Capturado.ContainsKey(c));

        private void Capturar(string ruta, string cuerpo)
        {
            if (ruta.EndsWith("/identidad", StringComparison.Ordinal))
            {
                foreach (var dato in JsonDocument.Parse(cuerpo).RootElement.EnumerateObject())
                {
                    Capturado[dato.Name.ToUpperInvariant()] = dato.Value.GetString()!;
                }
            }
            else if (ruta.EndsWith("/datos", StringComparison.Ordinal))
            {
                foreach (var dato in JsonDocument.Parse(cuerpo).RootElement.GetProperty("datos").EnumerateArray())
                {
                    Capturado[dato.GetProperty("campo").GetString()!] = dato.GetProperty("valor").GetString()!;
                }
            }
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

                if (ruta.EndsWith("/resumen", StringComparison.Ordinal) && servicios.FallosDeResumen > 0)
                {
                    // 409: no lo reintenta la resiliencia HTTP, sino el consumidor.
                    servicios.FallosDeResumen--;
                    return new(HttpStatusCode.Conflict);
                }

                if (servicios.Caida is { } caida && ruta.EndsWith(caida, StringComparison.Ordinal))
                {
                    // Choque técnico: falla la llamada, no es un rechazo de negocio.
                    return new(HttpStatusCode.Conflict)
                    {
                        Content = JsonContent.Create(new { codigo = "PRUEBA.CAMBIO", title = "caído" }),
                    };
                }

                if (ruta == "/v1/intenciones" && servicios.AlComprender is { } comprender)
                {
                    return new(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new { intencion = await comprender() }),
                    };
                }

                servicios.Capturar(ruta, cuerpo);
                object respuesta = ruta.Split('/')[^1] switch
                {
                    "campo-pendiente" or "datos" => new
                    {
                        errores = Array.Empty<object>(),
                        campoPendiente = servicios.Pendiente(),
                    },
                    "resumen" => new
                    {
                        resumen = $"Cédula: {servicios.Capturado["CEDULA"]}\nTeléfono: {servicios.Capturado["TELEFONO"]}",
                    },
                    "solicitudes" => new { estado = "EN_CAPTURA" },
                    "confirmacion" when ruta.StartsWith("/v1/citas/", StringComparison.Ordinal) => new
                    {
                        agencia = "LOJA",
                        fechaHora = DateTimeOffset.UtcNow.AddDays(2),
                    },
                    "MICRO" => new
                    {
                        montoMinimo = 500,
                        montoMaximo = 20000,
                        plazos = new[] { 12, 24 },
                    },
                    _ => General(ruta, cuerpo),
                };
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(respuesta) };
            }

            private object General(string ruta, string cuerpo) =>
                ruta switch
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
        }
    }
}
