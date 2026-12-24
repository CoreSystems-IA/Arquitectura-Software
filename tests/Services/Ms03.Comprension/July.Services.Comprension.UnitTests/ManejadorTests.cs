using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Comprension.TestShared;
using July.Services.Shared.Comprension;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace July.Services.Comprension.UnitTests;

public sealed class ManejadorTests : IDisposable
{
    private readonly LlmFalso _llm = new();
    private readonly CatalogoEnMemoria _catalogo = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RegistroEnMemoria<DetectarIntencionManejador> _registro = new();
    private readonly OpcionesComprension _opciones = new();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pasos_25_a_27_devuelve_la_linea_y_los_valores_y_publica_IntencionDetectada()
    {
        var conversacion = Guid.NewGuid();
        Responder(Datos.Respuesta(monto: "5000", plazo: "24", destino: " mercadería "));

        var resultado = await DetectarAsync("Necesito 5000 para mercadería de mi negocio a 2 años", conversacion);

        resultado.Should().Be(new IntencionDto(Intencion.Credito, "MICRO", 5000, 24, "mercadería"));
        var evento = _publicador.Eventos.Should().ContainSingle().Which.Should().BeOfType<IntencionDetectada>().Which;
        (evento.IdConversacion, evento.Intencion, evento.LineaCodigo)
            .Should()
            .Be((conversacion, Intencion.Credito, "MICRO"));
        evento.ClaveEnrutamiento.Should().Be("ms03.intencion-detectada");
        _registro.Mensajes.Should().BeEmpty();
    }

    [Theory]
    [InlineData("PREGUNTA_FRECUENTE", Intencion.PreguntaFrecuente)]
    [InlineData("HABLAR_CON_ASESOR", Intencion.HablarConAsesor)]
    [InlineData("RETIRAR_CONSENTIMIENTO", Intencion.RetirarConsentimiento)]
    [InlineData("DESCONOCIDA", Intencion.Desconocida)]
    public async Task Las_demas_intenciones_no_necesitan_linea(string modelo, Intencion esperada)
    {
        Responder(Datos.Respuesta(modelo, linea: null));

        (await DetectarAsync("hola")).Should().Be(new IntencionDto(esperada));
        _registro.Mensajes.Should().BeEmpty();
    }

    [Theory]
    [InlineData("NO_EXISTE", "para mi negocio")]
    [InlineData("VIVIENDA", "para mi negocio")]
    [InlineData(null, "para mi negocio")]
    [InlineData("MICRO", "quiero plata")]
    public async Task A7_un_credito_sin_linea_valida_es_DESCONOCIDA_y_conserva_los_valores(string? linea, string frase)
    {
        Responder(Datos.Respuesta(linea: linea, monto: "800", plazo: "12", destino: "útiles"));

        var resultado = await DetectarAsync($"{frase}, 800 a 12 meses");

        resultado.Should().Be(new IntencionDto(Intencion.Desconocida, null, 800, 12, "útiles"));
    }

    [Fact]
    public async Task La_linea_sale_con_el_codigo_del_catalogo()
    {
        Responder(Datos.Respuesta(linea: "micro"));

        (await DetectarAsync("mi negocio")).LineaCodigo.Should().Be("MICRO");
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("-500", "-12")]
    [InlineData("500.001", "0")]
    [InlineData("900", "36")]
    public async Task Los_valores_no_validos_o_ausentes_del_texto_se_descartan(string monto, string plazo)
    {
        Responder(Datos.Respuesta(monto: monto, plazo: plazo));

        var resultado = await DetectarAsync("para mi negocio 500.001 y -500, 0, -12");

        (resultado.Monto, resultado.Plazo).Should().Be((null, null));
        resultado.Intencion.Should().Be(Intencion.Credito);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("llamar al 0991234567")]
    [InlineData("[CEDULA]")]
    [InlineData("algo [raro]")]
    public async Task Un_destino_vacio_o_con_datos_personales_o_marcadores_se_descarta(string destino)
    {
        Responder(Datos.Respuesta(destino: destino));

        (await DetectarAsync("mi negocio")).Destino.Should().BeNull();
    }

    [Fact]
    public async Task El_destino_admite_200_caracteres_y_no_201()
    {
        Responder(Datos.Respuesta(destino: new string('a', 200)));
        (await DetectarAsync("mi negocio")).Destino.Should().HaveLength(200);

        Responder(Datos.Respuesta(destino: new string('a', 201)));
        (await DetectarAsync("mi negocio")).Destino.Should().BeNull();
    }

    [Fact]
    public async Task Al_modelo_no_llegan_datos_personales_y_el_texto_va_aparte_de_las_instrucciones()
    {
        Responder(Datos.Respuesta(monto: "15000"));

        var resultado = await DetectarAsync(
            "Soy 1712345678, ana@example.ec, 099 123 4567: quiero 15.000 para mi negocio"
        );

        _llm.Mensajes.Select(m => m.Role).Should().Equal(ChatRole.System, ChatRole.User);
        _llm.Mensajes[1].Text.Should().Be("Soy [CEDULA], [CORREO], [TELEFONO]: quiero 15.000 para mi negocio");
        _llm.Mensajes[0].Text.Should().Contain("MICRO").And.NotContain("15.000");
        string.Join(' ', _llm.Mensajes.Select(m => m.Text))
            .Should()
            .NotContainAny("1712345678", "ana@", "099 123 4567");
        _llm.Opciones!.ResponseFormat.Should().Be(ChatResponseFormat.Json);
        resultado.Monto.Should().Be(15000);
    }

    [Fact]
    public async Task Un_numero_anonimizado_no_vale_como_monto()
    {
        Responder(Datos.Respuesta(monto: "1712345678"));

        (await DetectarAsync("mi negocio, cédula 1712345678")).Monto.Should().BeNull();
    }

    [Theory]
    [InlineData("secreto-del-modelo no es JSON")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{\"intencion\":\"CREDITO\",\"monto\":\"secreto-del-modelo\"}")]
    [InlineData("{\"intencion\":\"secreto-del-modelo\",\"lineaCodigo\":\"MICRO\"}")]
    [InlineData("{}")]
    public async Task Una_respuesta_no_valida_es_DESCONOCIDA_con_aviso_sin_contenido(string respuesta)
    {
        Responder(respuesta);

        (await DetectarAsync("secreto-del-texto de mi negocio")).Should().Be(new IntencionDto(Intencion.Desconocida));

        _registro.Mensajes.Should().ContainSingle().Which.Should().NotContain("secreto");
        _publicador.Eventos.Should().ContainSingle();
    }

    [Fact]
    public async Task Si_el_modelo_falla_es_DESCONOCIDA_y_solo_se_registra_el_tipo_de_error()
    {
        _llm.Responder = _ => throw new HttpRequestException("secreto-del-proveedor");

        (await DetectarAsync("secreto-del-texto")).Intencion.Should().Be(Intencion.Desconocida);

        _registro.Mensajes.Should().ContainSingle().Which.Should().Contain("HttpRequestException");
        _registro.Mensajes.Single().Should().NotContain("secreto");
    }

    [Fact]
    public async Task Si_el_modelo_o_el_catalogo_agotan_el_tiempo_es_DESCONOCIDA()
    {
        _opciones.LimiteLlm = _opciones.LimiteCatalogo = TimeSpan.FromMilliseconds(50);
        var nunca = new TaskCompletionSource<string>(); // Ignora la cancelación.
        _llm.Responder = _ => nunca.Task;
        (await DetectarAsync("mi negocio")).Intencion.Should().Be(Intencion.Desconocida);

        _catalogo.Responder = async c =>
        {
            await Task.Delay(Timeout.Infinite, c);
            return [];
        };
        (await DetectarAsync("mi negocio")).Intencion.Should().Be(Intencion.Desconocida);
    }

    [Fact]
    public async Task Si_el_catalogo_falla_es_DESCONOCIDA_sin_llamar_al_modelo()
    {
        _catalogo.Responder = _ => throw new HttpRequestException("sin MS-08");

        (await DetectarAsync("mi negocio")).Intencion.Should().Be(Intencion.Desconocida);

        _llm.Mensajes.Should().BeEmpty();
        _registro.Mensajes.Should().ContainSingle().Which.Should().Contain("catálogo");
    }

    [Fact]
    public async Task La_cancelacion_del_cliente_se_propaga_y_no_publica()
    {
        using var cancelada = CancellationTokenSource.CreateLinkedTokenSource(Cancelacion);
        _llm.Responder = async c =>
        {
            await cancelada.CancelAsync();
            c.ThrowIfCancellationRequested();
            return string.Empty;
        };

        var detectar = () => Manejador().HandleAsync(new(Guid.NewGuid(), "mi negocio"), cancelada.Token);

        await detectar.Should().ThrowAsync<OperationCanceledException>();
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Si_publicar_falla_la_respuesta_sigue_siendo_correcta()
    {
        _publicador.Fallo = new TimeoutException("secreto-del-broker");

        (await DetectarAsync("mi negocio")).Intencion.Should().Be(Intencion.Credito);

        _registro.Mensajes.Should().ContainSingle().Which.Should().Contain("TimeoutException");
        _registro.Mensajes.Single().Should().NotContain("secreto");
    }

    [Fact]
    public void El_validador_exige_conversacion_y_texto_de_1_a_4096()
    {
        var validador = new DetectarIntencionValidador();

        validador
            .Validate(new DetectarIntencionComando(Guid.NewGuid(), new string('a', 4096)))
            .IsValid.Should()
            .BeTrue();
        validador.Validate(new DetectarIntencionComando(Guid.NewGuid(), "a")).IsValid.Should().BeTrue();
        foreach (var texto in new[] { null, string.Empty, "  ", new string('a', 4097) })
        {
            validador.Validate(new DetectarIntencionComando(Guid.NewGuid(), texto)).IsValid.Should().BeFalse();
        }

        validador.Validate(new DetectarIntencionComando(Guid.Empty, "a")).IsValid.Should().BeFalse();
    }

    public void Dispose() => _llm.Dispose();

    private void Responder(string respuesta) => _llm.Responder = _ => Task.FromResult(respuesta);

    private DetectarIntencionManejador Manejador() =>
        new(_llm, _catalogo, _publicador, Options.Create(_opciones), _registro);

    private async Task<IntencionDto> DetectarAsync(string texto, Guid? conversacion = null) =>
        (await Manejador().HandleAsync(new(conversacion ?? Guid.NewGuid(), texto), Cancelacion)).Valor;
}
