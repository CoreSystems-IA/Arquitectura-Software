using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Canales.Contracts;
using July.Services.Canales.Dtos.V1;
using July.Services.Canales.Features;
using July.Services.Canales.Features.AbrirSesion.V1;
using July.Services.Canales.Features.EnviarMensaje.V1;
using July.Services.Canales.Features.PublicarEntrantes.V1;
using July.Services.Canales.Features.RecibirMensajeWeb.V1;
using July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;
using July.Services.Canales.Shared.Clients;
using July.Services.Canales.Shared.Extensions;
using July.Services.Canales.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.UnitTests;

/// <summary>Casos de uso tal como los registra <c>AddCanalesCasosDeUso</c>, con dobles en los puertos.</summary>
public sealed class ManejadoresTests : IDisposable
{
    private const string Pagina = "https://coop.july.prueba/creditos?utm_campaign=NAVIDAD";

    private readonly Reloj _reloj = new();
    private readonly ColaEnMemoria _cola = new();
    private readonly SalidaWebEnMemoria _web = new();
    private readonly CanalWhatsappEnMemoria _whatsapp = new();
    private readonly CampanasEnMemoria _campanas = new();
    private readonly OutboxEnMemoria _outbox = new();
    private readonly Registros _registros = new();
    private readonly CifradorColumna _cifrador = Datos.Cifrador();
    private readonly OpcionesCanales _opciones = new();
    private readonly Verificador _verificador = new();
    private readonly SesionesEnMemoria _sesiones;
    private readonly AvisosEnMemoria _avisos;
    private readonly ServiceProvider _servicios;
    private readonly IServiceScope _alcance;

    public ManejadoresTests()
    {
        _sesiones = new(_reloj);
        _avisos = new(_reloj);
        var servicios = new ServiceCollection()
            .AddLogging(l => l.AddProvider(_registros))
            .AddSingleton<TimeProvider>(_reloj)
            .AddSingleton(Options.Create(_opciones))
            .AddSingleton<IColaEntrada>(_cola)
            .AddSingleton<ISesionesWeb>(_sesiones)
            .AddSingleton<ISalidaWeb>(_web)
            .AddSingleton<IAvisosEspera>(_avisos)
            .AddSingleton<ICanalWhatsapp>(_whatsapp)
            .AddSingleton<ICampanas>(_campanas)
            .AddSingleton<IRegistroEntrantes>(_outbox)
            .AddSingleton<IEventPublisher>(_outbox)
            .AddSingleton<IVerificadorFirmaWhatsapp>(_verificador)
            .AddSingleton(_cifrador);
        servicios.AddCanalesCasosDeUso();
        _servicios = servicios.BuildServiceProvider(validateScopes: true);
        _alcance = _servicios.CreateScope();
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _alcance.Dispose();
        _servicios.Dispose();
    }

    [Fact]
    public async Task Paso_1a_y_2a_abre_una_sesion_guardada_solo_por_su_huella_durante_24_horas()
    {
        var token = await AbrirAsync();
        var otro = await AbrirAsync();

        token.Should().MatchRegex("^[A-Za-z0-9_-]{43}$").And.NotBe(otro);
        var (sesion, vence) = _sesiones.Sesiones[Huella.De(token)];
        sesion.PaginaOrigen.Should().Be(Pagina);
        vence.Should().Be(_reloj.Ahora.AddHours(24));
        string.Join(' ', _sesiones.Sesiones.Keys).Should().NotContain(token);
    }

    [Theory]
    [InlineData("https://coop.july.prueba", true)]
    [InlineData("http://coop.july.prueba/a?b=1", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("/creditos", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ftp://coop.july.prueba", false)]
    public void El_validador_de_la_sesion_exige_una_URL_http(string? pagina, bool valida) =>
        new AbrirSesionValidador().Validate(new AbrirSesionComando(pagina)).IsValid.Should().Be(valida);

    [Fact]
    public void La_pagina_de_origen_admite_hasta_2048_caracteres()
    {
        var justa = "https://a.ec/" + new string('a', 2048 - 13);
        new AbrirSesionValidador().Validate(new AbrirSesionComando(justa)).IsValid.Should().BeTrue();
        new AbrirSesionValidador().Validate(new AbrirSesionComando(justa + "a")).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("a", "hola", true)]
    [InlineData(null, "hola", false)]
    [InlineData("a", "", false)]
    [InlineData("a", null, false)]
    public void El_validador_del_mensaje_web_exige_identificador_y_contenido(string? id, string? texto, bool valido) =>
        new CuerpoMensajeWebValidador().Validate(new CuerpoMensajeWeb(id, texto)).IsValid.Should().Be(valido);

    [Theory]
    [InlineData(63, 4096, true)]
    [InlineData(64, 1, false)]
    [InlineData(1, 4097, false)]
    public void El_validador_del_mensaje_web_limita_los_largos(int id, int texto, bool valido) =>
        new CuerpoMensajeWebValidador()
            .Validate(new CuerpoMensajeWeb(new string('a', id), new string('b', texto)))
            .IsValid.Should()
            .Be(valido);

    [Fact]
    public async Task Paso_3a_a_6a_encola_el_mensaje_web_en_formato_comun_sin_el_token()
    {
        var token = await AbrirAsync();

        (await WebAsync(token, "m1", "Quiero un crédito")).Valor.Should().BeTrue();

        var mensaje = _cola.Pendientes.Should().ContainSingle().Which.Mensaje!;
        mensaje.Canal.Should().Be(TipoCanal.Web);
        mensaje.HuellaSesion.Should().Be(Huella.De(token));
        mensaje.TelefonoCifrado.Should().BeNull();
        mensaje.IdExterno.Should().Be($"{Huella.De(token)}:m1");
        mensaje.Tipo.Should().Be(TipoMensaje.Texto);
        mensaje.Contenido.Should().Be("Quiero un crédito");
        mensaje.FechaHora.Should().Be(_reloj.Ahora);
        mensaje.CampanaEtiqueta.Should().Be("NAVIDAD");
        JsonSerializer.Serialize(mensaje).Should().NotContain(token);
    }

    [Fact]
    public async Task Un_mensaje_web_repetido_se_descarta_sin_afectar_a_otra_sesion()
    {
        var uno = await AbrirAsync();
        var dos = await AbrirAsync();

        (await WebAsync(uno, "m1")).Valor.Should().BeTrue();
        (await WebAsync(uno, "m1")).Valor.Should().BeFalse();
        (await WebAsync(dos, "m1")).Valor.Should().BeTrue();

        _cola.Pendientes.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("token-inventado")]
    public async Task Un_token_ausente_o_desconocido_es_SESION_INVALIDA(string? token)
    {
        var resultado = await WebAsync(token, "m1");

        resultado.Error.Codigo.Should().Be("MS01.SESION_INVALIDA");
        resultado.Error.Tipo.Should().Be(TipoError.NoAutorizado);
        _cola.Pendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task Una_sesion_vencida_es_SESION_INVALIDA()
    {
        var token = await AbrirAsync();
        _reloj.Ahora = _reloj.Ahora.AddHours(24);

        (await WebAsync(token, "m1")).Error.Codigo.Should().Be("MS01.SESION_INVALIDA");
    }

    [Fact]
    public async Task Paso_2_a_5_encola_el_mensaje_de_WhatsApp_con_el_telefono_cifrado()
    {
        var resultado = await WebhookAsync(Texto("wamid.1", "Hola"));

        resultado.Valor.Should().Be(1);
        var mensaje = _cola.Pendientes.Should().ContainSingle().Which.Mensaje!;
        mensaje.Canal.Should().Be(TipoCanal.Whatsapp);
        mensaje.IdExterno.Should().Be(Huella.De("wamid.1"));
        mensaje.Tipo.Should().Be(TipoMensaje.Texto);
        mensaje.Contenido.Should().Be("Hola");
        mensaje.HuellaSesion.Should().BeNull();
        mensaje.FechaHora.Should().Be(DateTimeOffset.FromUnixTimeSeconds(1798124400));
        mensaje.CampanaEtiqueta.Should().BeNull();
        _cifrador.Descifrar(Convert.FromBase64String(mensaje.TelefonoCifrado!)).Should().Be(Datos.Telefono);
        SinDatosEnClaro(JsonSerializer.Serialize(mensaje));
    }

    [Theory]
    [InlineData(
        """{"type":"image","image":{"id":"media-1","caption":"mi local"}}""",
        "IMAGEN",
        "mi local",
        null,
        "media-1"
    )]
    [InlineData("""{"type":"image","image":{"id":"media-1"}}""", "IMAGEN", "", null, "media-1")]
    [InlineData("""{"type":"audio","audio":{"id":"media-2"}}""", "AUDIO", "", null, "media-2")]
    [InlineData(
        """{"type":"interactive","interactive":{"button_reply":{"id":"b1","title":"Sí"}}}""",
        "TEXTO",
        "Sí",
        "b1",
        null
    )]
    [InlineData(
        """{"type":"interactive","interactive":{"list_reply":{"id":"l1","title":"Micro"}}}""",
        "TEXTO",
        "Micro",
        "l1",
        null
    )]
    public async Task Cada_tipo_admitido_se_traduce_al_formato_comun(
        string parte,
        string tipo,
        string contenido,
        string? opcion,
        string? adjunto
    )
    {
        await WebhookAsync(
            $$"""{"id":"wamid.t","from":"{{Datos.TelefonoMeta}}","timestamp":"1798124400",{{parte[1..]}}"""
        );

        var mensaje = _cola.Pendientes.Should().ContainSingle().Which.Mensaje!;
        ValorCls.De(mensaje.Tipo).Should().Be(tipo);
        mensaje.Contenido.Should().Be(contenido);
        mensaje.Opciones.Should().Equal(opcion is null ? [] : [opcion]);
        mensaje.Adjuntos.Should().Equal(adjunto is null ? [] : [adjunto]);
        mensaje.FechaHora.Should().Be(_reloj.Ahora);
    }

    [Theory]
    [InlineData("""{"id":"w","from":"593991234567","type":"sticker"}""", "sticker")]
    [InlineData("""{"id":"w","from":"593991234567","type":"text"}""", "text")]
    [InlineData("""{"id":"w","from":"593991234567","type":"image"}""", "image")]
    [InlineData("""{"id":"w","from":"593991234567","type":"audio"}""", "audio")]
    [InlineData("""{"id":"w","from":"593991234567","type":"interactive","interactive":{}}""", "interactive")]
    [InlineData("""{"id":"w","from":"593991234567"}""", "desconocido")]
    [InlineData("""{"from":"593991234567","type":"text","text":{"body":"a"}}""", "text")]
    [InlineData("""{"id":"w","type":"text","text":{"body":"a"}}""", "text")]
    [InlineData("""{"id":"w","from":"14155550100","type":"text","text":{"body":"a"}}""", "text")]
    [InlineData("""{"id":"w","from":"593222345678","type":"text","text":{"body":"a"}}""", "text")]
    [InlineData("""{"id":"w","from":"5939912345ab","type":"text","text":{"body":"a"}}""", "text")]
    public async Task Lo_que_no_se_admite_se_ignora_registrando_solo_el_tipo(string mensaje, string tipo)
    {
        var resultado = await WebhookAsync(mensaje, Texto("wamid.bueno", "sigue"));

        resultado.Valor.Should().Be(1);
        _cola.Pendientes.Should().ContainSingle().Which.Mensaje!.IdExterno.Should().Be(Huella.De("wamid.bueno"));
        _registros
            .Lineas.Should()
            .ContainSingle()
            .Which.Trim()
            .Should()
            .Be($"Mensaje de WhatsApp ignorado, de tipo {tipo}.");
    }

    [Fact]
    public async Task Un_identificador_de_mas_de_128_caracteres_se_ignora()
    {
        (await WebhookAsync(Texto(new string('w', 129), "a"))).Valor.Should().Be(0);
        (await WebhookAsync(Texto(new string('w', 128), "a"))).Valor.Should().Be(1);
    }

    [Fact]
    public async Task Varios_mensajes_por_peticion_y_los_repetidos_se_descartan()
    {
        var resultado = await WebhookAsync(Texto("a", "1"), Texto("b", "2"), Texto("a", "1"));

        resultado.Valor.Should().Be(2);
        (await WebhookAsync(Texto("b", "2"))).Valor.Should().Be(0);
        _cola.Pendientes.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("""{"entry":[{"changes":[{"value":{"statuses":[{"status":"read"}]}}]}]}""")]
    [InlineData("""{"entry":[null,{"changes":[null,{"value":{"messages":[null]}}]},{}]}""")]
    [InlineData("{}")]
    public async Task Los_statuses_y_las_entradas_vacias_se_ignoran(string cuerpo) =>
        (await EnviarWebhookAsync(cuerpo)).Valor.Should().Be(0);

    [Theory]
    [InlineData("no es json")]
    [InlineData("null")]
    [InlineData("""{"entry":5}""")]
    public async Task Un_cuerpo_ilegible_es_un_error_de_validacion(string cuerpo) =>
        (await EnviarWebhookAsync(cuerpo)).Error.Codigo.Should().Be("MS01.VALIDACION");

    [Fact]
    public async Task El_cuerpo_admite_hasta_256_KB()
    {
        var justo = "{}".PadRight(256 * 1024);

        (await EnviarWebhookAsync(justo)).Exito.Should().BeTrue();
        (await EnviarWebhookAsync(justo + " ")).Error.Codigo.Should().Be("MS01.CUERPO_DEMASIADO_GRANDE");
    }

    [Fact]
    public async Task Paso_4c_y_5c_una_firma_invalida_no_encola_nada()
    {
        _verificador.Valida = false;

        var resultado = await WebhookAsync(Texto("a", "1"));

        resultado.Error.Codigo.Should().Be("MS01.FIRMA_INVALIDA");
        resultado.Error.Tipo.Should().Be(TipoError.NoAutorizado);
        _cola.Pendientes.Should().BeEmpty();
        Rechazos().Should().ContainSingle().Which.Should().Contain("FIRMA_INVALIDA");
    }

    [Theory]
    [InlineData(-300, true)]
    [InlineData(-301, false)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public async Task Solo_se_admiten_mensajes_a_5_minutos_o_menos_de_la_hora_actual(int segundos, bool admite)
    {
        var hora = _reloj.Ahora.AddSeconds(segundos).ToUnixTimeSeconds();

        var resultado = await WebhookAsync(Texto("wamid.1", "Hola").Replace("1798124400", $"{hora}"));

        resultado.Valor.Should().Be(admite ? 1 : 0);
        _cola.Pendientes.Should().HaveCount(admite ? 1 : 0);
        Rechazos().Should().HaveCount(admite ? 0 : 1).And.OnlyContain(l => l.Contains("FUERA_DE_VENTANA"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ayer")]
    [InlineData("-1798124400")]
    [InlineData("99999999999999")]
    public async Task Sin_una_hora_valida_el_mensaje_queda_fuera_de_ventana(string hora)
    {
        var resultado = await WebhookAsync(Texto("wamid.1", "Hola").Replace("1798124400", hora));

        resultado.Valor.Should().Be(0);
        Rechazos().Should().ContainSingle().Which.Should().Contain("FUERA_DE_VENTANA");
    }

    [Fact]
    public async Task Un_mensaje_repetido_queda_como_evento_de_seguridad_sin_datos_personales()
    {
        await WebhookAsync(Texto("wamid.1", "Hola"));
        Rechazos().Should().BeEmpty();

        await WebhookAsync(Texto("wamid.1", "Hola"));

        var evento = Rechazos().Should().ContainSingle().Which;
        evento.Should().Contain("REPETIDO").And.Contain(Huella.De("wamid.1")).And.NotContain("wamid.1");
        SinDatosEnClaro(evento);
    }

    [Theory]
    [InlineData(false, "Development", false)]
    [InlineData(true, "Production", false)]
    [InlineData(true, "Staging", false)]
    [InlineData(false, "Production", false)]
    [InlineData(true, "Development", true)]
    public void Sin_firma_valida_se_rechaza_salvo_en_desarrollo_y_pidiendolo(
        bool omitir,
        string entorno,
        bool acepta
    ) => Firma("secreto", omitir, entorno).VerificarAutenticidad(default, "sha256=cualquiera").Should().Be(acepta);

    // Vector calculado aparte: printf '{"a":"ñ"}' | openssl dgst -sha256 -hmac secreto-de-prueba
    [Theory]
    [InlineData("sha256=bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3be", true)]
    [InlineData("sha256=BDB8C143BBCF73885823B147058B47ACA3ED420CE1621D4678BF6679FB8BF3BE", true)]
    [InlineData("bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3be", false)]
    [InlineData("sha1=bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3be", false)]
    [InlineData("SHA256=bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3be", false)]
    [InlineData("sha256=bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3be00", false)]
    [InlineData("sha256=bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3", false)]
    [InlineData("sha256=zzbdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3", false)]
    [InlineData("sha256=0000000000000000000000000000000000000000000000000000000000000000", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void La_firma_es_el_HMAC_SHA256_del_cuerpo_crudo(string? firma, bool valida) =>
        Firma("secreto-de-prueba")
            .VerificarAutenticidad(Encoding.UTF8.GetBytes("""{"a":"ñ"}"""), firma)
            .Should()
            .Be(valida);

    [Fact]
    public void Un_byte_cambiado_en_el_cuerpo_u_otro_secreto_invalidan_la_firma()
    {
        const string Valida = "sha256=bdb8c143bbcf73885823b147058b47aca3ed420ce1621d4678bf6679fb8bf3be";

        Firma("secreto-de-prueba")
            .VerificarAutenticidad(Encoding.UTF8.GetBytes("""{"a":"n"}"""), Valida)
            .Should()
            .BeFalse();
        Firma("otro-secreto").VerificarAutenticidad(Encoding.UTF8.GetBytes("""{"a":"ñ"}"""), Valida).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Sin_secreto_se_rechaza_todo_aunque_la_firma_use_la_llave_vacia(string? secreto)
    {
        var firma = Convert.ToHexStringLower(System.Security.Cryptography.HMACSHA256.HashData([], "{}"u8));

        Firma(secreto).VerificarAutenticidad("{}"u8.ToArray(), $"sha256={firma}").Should().BeFalse();
    }

    [Theory]
    [InlineData("https://a.ec/?utm_campaign=NAVIDAD&x=1", "anuncio-1", "NAVIDAD")]
    [InlineData("https://a.ec/?x=1", "anuncio-1", "anuncio-1")]
    [InlineData("https://a.ec/?utm_campaign=", "anuncio-1", "anuncio-1")]
    [InlineData("no es url", "anuncio-1", "anuncio-1")]
    [InlineData("https://a.ec/", null, null)]
    [InlineData(null, " ", null)]
    public void La_etiqueta_de_campana_sale_del_utm_o_del_anuncio(string? url, string? id, string? etiqueta) =>
        Campanas.Etiqueta(url, id).Should().Be(etiqueta);

    [Fact]
    public void La_etiqueta_se_recorta_a_120() =>
        Campanas.Etiqueta(null, new string('c', 130)).Should().HaveLength(120);

    [Fact]
    public async Task La_campana_de_WhatsApp_llega_por_referral()
    {
        await WebhookAsync(
            $$$"""{"id":"r","from":"{{{Datos.TelefonoMeta}}}","timestamp":"1798124400","type":"text","text":{"body":"a"},"referral":{"source_url":"https://fb.prueba/x","source_id":"120210"}}"""
        );

        _cola.Pendientes[0].Mensaje!.CampanaEtiqueta.Should().Be("120210");
    }

    [Fact]
    public async Task Paso_5_a_7_publica_MensajeRecibido_igual_en_ambos_canales_y_confirma()
    {
        _campanas.Campanas.Add(Datos.Campana("NAVIDAD"));
        var token = await AbrirAsync();
        await WebAsync(token, "m1");
        await WebhookAsync(Texto("wamid.1", "Hola"));
        var encolados = _cola.Pendientes.Select(e => e.Mensaje!).ToList();

        (await PublicarAsync()).Should().Be(2);

        var eventos = _outbox.Eventos.Cast<MensajeRecibido>().ToList();
        eventos.Select(e => e.Id).Should().Equal(encolados.Select(m => m.IdMensaje));
        eventos.Should().OnlyContain(e => e.Id == e.IdMensaje);
        eventos[0].CampanaCodigo.Should().Be("NAVIDAD");
        eventos[0].HuellaSesion.Should().Be(Huella.De(token));
        eventos[1].CampanaEtiqueta.Should().BeNull("sin campaña es origen directo");
        eventos[1].CampanaCodigo.Should().BeNull();
        eventos[1].TelefonoCifrado.Should().Be(encolados[1].TelefonoCifrado);
        _cola.Pendientes.Should().BeEmpty();
        SinDatosEnClaro(JsonSerializer.Serialize(eventos), token);
        SinDatosEnClaro(string.Join(' ', _registros.Lineas), token);
    }

    [Theory]
    [InlineData(false, null, null)]
    [InlineData(true, "2026-12-25", null)]
    [InlineData(true, null, "2026-12-23")]
    public async Task Una_campana_no_vigente_deja_la_etiqueta_sin_codigo(bool vigente, string? inicio, string? fin)
    {
        _campanas.Campanas.Add(
            Datos.Campana(
                "NAVIDAD",
                vigente,
                inicio is null ? null : DateOnly.Parse(inicio, null),
                fin is null ? null : DateOnly.Parse(fin, null)
            )
        );
        await WebAsync(await AbrirAsync(), "m1");

        await PublicarAsync();

        var evento = (MensajeRecibido)_outbox.Eventos.Single();
        evento.CampanaEtiqueta.Should().Be("NAVIDAD");
        evento.CampanaCodigo.Should().BeNull();
    }

    [Fact]
    public async Task La_vigencia_se_mira_con_la_fecha_de_Ecuador()
    {
        // A las 03:00 UTC del 25 en Ecuador todavía es 24.
        _reloj.Ahora = new(2026, 12, 25, 3, 0, 0, TimeSpan.Zero);
        _campanas.Campanas.Add(Datos.Campana("NAVIDAD", fin: new DateOnly(2026, 12, 24)));
        await WebAsync(await AbrirAsync(), "m1");

        await PublicarAsync();

        ((MensajeRecibido)_outbox.Eventos.Single()).CampanaCodigo.Should().Be("NAVIDAD");
    }

    [Fact]
    public async Task Si_falla_el_guardado_no_se_confirma_y_despues_sale_con_el_mismo_Id()
    {
        await WebhookAsync(Texto("a", "1"));
        var id = _cola.Pendientes[0].Mensaje!.IdMensaje;
        _outbox.FallaAlGuardar = true;

        var publicar = PublicarAsync;
        await publicar.Should().ThrowAsync<InvalidOperationException>();
        _cola.Pendientes.Should().HaveCount(1);

        _outbox.FallaAlGuardar = false;
        await PublicarAsync();
        _outbox.Eventos.Should().ContainSingle().Which.Id.Should().Be(id);
    }

    [Fact]
    public async Task Una_entrada_ya_guardada_pero_sin_confirmar_no_se_publica_otra_vez()
    {
        await WebhookAsync(Texto("a", "1"));
        var mensaje = _cola.Pendientes[0].Mensaje!;
        await _outbox.PublishAsync(new Previo { Id = mensaje.IdMensaje }, Cancelacion);
        await _outbox.GuardarAsync(Cancelacion);

        (await PublicarAsync()).Should().Be(1);

        _outbox.Eventos.Should().ContainSingle();
        _cola.Pendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task Una_entrada_ilegible_no_bloquea_la_cola()
    {
        _cola.AgregarIlegible();
        await WebhookAsync(Texto("a", "1"));

        (await PublicarAsync()).Should().Be(2);

        _outbox.Eventos.Should().ContainSingle();
        _cola.Pendientes.Should().BeEmpty();
        _registros.Lineas.Should().Contain(l => l.Contains("ilegible", StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_salida_se_limita_a_la_capacidad_por_minuto()
    {
        _opciones.CapacidadPorMinuto = 3;
        _opciones.TamanoLote = 2;
        await WebhookAsync([.. Enumerable.Range(0, 5).Select(i => Texto($"w{i}", "a"))]);

        (await PublicarAsync()).Should().Be(2);
        (await PublicarAsync()).Should().Be(1);
        (await PublicarAsync()).Should().Be(0);
        _reloj.Ahora = _reloj.Ahora.AddSeconds(59);
        (await PublicarAsync()).Should().Be(0);
        _reloj.Ahora = _reloj.Ahora.AddSeconds(1);
        (await PublicarAsync()).Should().Be(2);
        (await PublicarAsync()).Should().Be(0, "la cola está vacía");
    }

    [Fact]
    public async Task Paso_11d_a_14d_en_un_pico_avisa_una_vez_por_remitente_sin_usar_la_cola()
    {
        _opciones.CapacidadPorMinuto = 2;

        await WebhookAsync(Texto("a", "1"), Texto("b", "2"));
        _whatsapp.Enviados.Should().BeEmpty("la cola todavía no supera la capacidad");

        await WebhookAsync(Texto("c", "3"), Texto("d", "4"), Texto("e", "5"));

        var (telefono, aviso) = _whatsapp.Enviados.Should().ContainSingle().Subject;
        telefono.Should().Be(Datos.Telefono);
        aviso.Tipo.Should().Be(TipoMensaje.Aviso);
        aviso.Contenido.Should().Contain("2 minutos");
        _cola.Pendientes.Should().HaveCount(5);
        SinDatosEnClaro(string.Join(' ', _avisos.Remitentes));

        var token = await AbrirAsync();
        await WebAsync(token, "m1");
        await WebAsync(token, "m2");
        var web = _web.Mensajes.Should().ContainSingle().Subject;
        web.Huella.Should().Be(Huella.De(token));
        web.Mensaje.Contenido.Should().Contain("3 minutos");

        _reloj.Ahora = _reloj.Ahora.AddHours(1);
        await WebhookAsync(Texto("f", "6").Replace("1798124400", $"{_reloj.Ahora.ToUnixTimeSeconds()}"));
        _whatsapp.Enviados.Should().HaveCount(2, "la marca venció");
    }

    [Fact]
    public async Task No_avisa_si_la_espera_no_pasa_del_umbral_ni_por_un_duplicado()
    {
        _opciones.CapacidadPorMinuto = 1;
        _opciones.UmbralAviso = 2;
        await WebhookAsync(Texto("a", "1"), Texto("b", "2"));
        _whatsapp.Enviados.Should().BeEmpty();

        await WebhookAsync(Texto("c", "3"));
        _whatsapp.Enviados.Should().ContainSingle();

        _reloj.Ahora = _reloj.Ahora.AddHours(2);
        await WebhookAsync(Texto("c", "3").Replace("1798124400", $"{_reloj.Ahora.ToUnixTimeSeconds()}"));
        _whatsapp.Enviados.Should().ContainSingle();
    }

    [Fact]
    public async Task Un_aviso_que_falla_no_falla_la_recepcion_ni_filtra_el_telefono()
    {
        _opciones.CapacidadPorMinuto = 1;
        _whatsapp.Fallo = new InvalidOperationException($"sin línea con {Datos.Telefono}");

        var resultado = await WebhookAsync(Texto("a", "1"), Texto("b", "2"), Texto("c", "3"));

        resultado.Valor.Should().Be(3);
        _registros.Lineas.Should().Contain(l => l.Contains("aviso de espera", StringComparison.Ordinal));
        SinDatosEnClaro(string.Join(' ', _registros.Lineas));
    }

    [Theory]
    [InlineData(TipoCanal.Whatsapp)]
    [InlineData(TipoCanal.Web)]
    public async Task Paso_11_y_12_envia_por_el_canal_y_publica_MensajeEntregado(TipoCanal canal)
    {
        var mensaje = Salida(canal);

        (await ManejarAsync<EnviarMensajeComando, bool>(new(mensaje))).Exito.Should().BeTrue();
        await _outbox.GuardarAsync(Cancelacion);

        if (canal == TipoCanal.Whatsapp)
        {
            _whatsapp.Enviados.Single().Telefono.Should().Be(Datos.Telefono);
            _web.Mensajes.Should().BeEmpty();
        }
        else
        {
            _web.Mensajes.Single().Huella.Should().Be("huella");
            _whatsapp.Enviados.Should().BeEmpty();
        }

        var evento = _outbox.Eventos.Should().ContainSingle().Which.Should().BeOfType<MensajeEntregado>().Subject;
        evento.IdMensaje.Should().Be(mensaje.IdMensaje);
        evento.IdConversacion.Should().Be(mensaje.IdConversacion);
        evento.Canal.Should().Be(canal);
        evento.FechaHora.Should().Be(_reloj.Ahora);
        SinDatosEnClaro(JsonSerializer.Serialize<object>(evento));
    }

    [Theory]
    [InlineData(TipoCanal.Whatsapp)]
    [InlineData(TipoCanal.Web)]
    public async Task Un_comando_sin_destinatario_de_su_canal_falla(TipoCanal canal)
    {
        var mensaje = Salida(canal) with
        {
            TelefonoCifrado = canal == TipoCanal.Whatsapp ? null : "x",
            HuellaSesion = canal == TipoCanal.Web ? string.Empty : "x",
        };

        var resultado = await ManejarAsync<EnviarMensajeComando, bool>(new(mensaje));

        resultado.Error.Codigo.Should().Be("MS01.SIN_DESTINATARIO");
        _whatsapp.Enviados.Should().BeEmpty();
        _web.Mensajes.Should().BeEmpty();
    }

    [Fact]
    public async Task El_WhatsApp_simulado_registra_solo_el_identificador()
    {
        using var fabrica = LoggerFactory.Create(l => l.AddProvider(_registros));
        var canal = new CanalWhatsappSimulado(fabrica.CreateLogger<CanalWhatsappSimulado>());
        var mensaje = new MensajeSalida(Guid.NewGuid(), TipoMensaje.Texto, "contenido reservado", [], []);

        await canal.EnviarAsync(Datos.Telefono, mensaje, Cancelacion);

        var linea = _registros.Lineas.Should().ContainSingle().Subject;
        linea.Should().Contain(mensaje.IdMensaje.ToString()).And.NotContain("reservado");
        SinDatosEnClaro(linea);
    }

    [Fact]
    public async Task El_trabajador_sigue_tras_un_ciclo_fallido()
    {
        _opciones.IntervaloPublicacion = TimeSpan.FromMilliseconds(20);
        _outbox.FallaAlGuardar = true;
        await WebhookAsync(Texto("a", "1"));
        using var trabajador = new PublicadorEntrantesTrabajador(
            _servicios.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(_opciones),
            NullLogger<PublicadorEntrantesTrabajador>.Instance
        );
        await trabajador.StartAsync(Cancelacion);
        await Task.Delay(100, Cancelacion);
        _cola.Pendientes.Should().HaveCount(1);

        _outbox.FallaAlGuardar = false;

        var limite = DateTime.UtcNow.AddSeconds(10);
        while (_cola.Pendientes.Count > 0)
        {
            DateTime.UtcNow.Should().BeBefore(limite);
            await Task.Delay(20, Cancelacion);
        }

        await trabajador.StopAsync(Cancelacion);
    }

    private static VerificadorFirmaWhatsapp Firma(
        string? secreto,
        bool omitir = false,
        string entorno = "Production"
    ) =>
        new(
            Options.Create(new OpcionesCanales { SecretoAppWhatsapp = secreto, OmitirFirmaWebhook = omitir }),
            new Entorno { EnvironmentName = entorno },
            NullLogger<VerificadorFirmaWhatsapp>.Instance
        );

    private static string Texto(string id, string texto) =>
        $$$"""{"id":"{{{id}}}","from":"{{{Datos.TelefonoMeta}}}","timestamp":"1798124400","type":"text","text":{"body":"{{{texto}}}"}}""";

    private static void SinDatosEnClaro(string texto, string? token = null)
    {
        texto.Should().NotContain(Datos.Telefono).And.NotContain(Datos.TelefonoMeta).And.NotContain("991234567");
        if (token is not null)
        {
            texto.Should().NotContain(token);
        }
    }

    private EnviarMensaje Salida(TipoCanal canal) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            canal,
            canal == TipoCanal.Whatsapp ? Convert.ToBase64String(_cifrador.Cifrar(Datos.Telefono)) : null,
            canal == TipoCanal.Web ? "huella" : null,
            TipoMensaje.Texto,
            "Hola",
            [],
            []
        );

    private IEnumerable<string> Rechazos() =>
        _registros.Lineas.Where(l => l.StartsWith("Evento de seguridad", StringComparison.Ordinal));

    private Task<Result<T>> ManejarAsync<TComando, T>(TComando comando)
        where TComando : ICommand<T> =>
        _alcance.ServiceProvider.GetRequiredService<ICommandHandler<TComando, T>>().HandleAsync(comando, Cancelacion);

    private async Task<string> AbrirAsync() =>
        (await ManejarAsync<AbrirSesionComando, SesionDto>(new(Pagina))).Valor.TokenSesion;

    private Task<Result<bool>> WebAsync(string? token, string id, string texto = "Hola") =>
        ManejarAsync<RecibirMensajeWebComando, bool>(new(token, id, texto));

    private Task<Result<int>> EnviarWebhookAsync(string cuerpo) =>
        ManejarAsync<RecibirMensajeWhatsappComando, int>(new(Encoding.UTF8.GetBytes(cuerpo), "firma"));

    private Task<Result<int>> WebhookAsync(params string[] mensajes) =>
        EnviarWebhookAsync(
            $$$"""{"object":"whatsapp_business_account","entry":[{"changes":[{"value":{"messages":[{{{string.Join(',', mensajes)}}}]}}]}]}"""
        );

    private async Task<int> PublicarAsync() => (await ManejarAsync<PublicarEntrantesComando, int>(new())).Valor;

    private sealed record Previo : IntegrationEvent
    {
        public override string ClaveEnrutamiento => "prueba.previo";
    }

    private sealed class Verificador : IVerificadorFirmaWhatsapp
    {
        public bool Valida { get; set; } = true;

        public bool VerificarAutenticidad(ReadOnlyMemory<byte> cuerpo, string? firma) => Valida;
    }

    private sealed class Entorno : IHostEnvironment
    {
        public required string EnvironmentName { get; set; }

        public string ApplicationName { get; set; } = "pruebas";

        public string ContentRootPath { get; set; } = ".";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
