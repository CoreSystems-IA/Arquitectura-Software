using System.Text.Json;
using July.BuildingBlocks.Core.Results;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Catalogo.Features.AplicarTasa.V1;
using July.Services.Catalogo.Features.ConsultarCatalogo.V1;
using July.Services.Catalogo.Features.PublicarLinea.V1;
using July.Services.Catalogo.TestShared;
using July.Services.Shared.Catalogo;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Catalogo.UnitTests;

public class ManejadoresTests
{
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly RepositorioEnMemoria _repositorio = new();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public static TheoryData<string, PublicarLineaPeticion, string?> Peticiones()
    {
        var p = Datos.Peticion();
        var datos = new TheoryData<string, PublicarLineaPeticion, string?>
        {
            { "válida", p, null },
            {
                "límites",
                p with
                {
                    Codigo = new string('A', 20),
                    Nombre = new string('n', 120),
                    MontoMinimo = 0.01m,
                    MontoMaximo = 0.01m,
                    Plazos = [1, 32767],
                    PalabrasClave = [new string('p', 60)],
                    Requisitos = null,
                    RequisitosAfiliacion = [new string('r', 200)],
                    SeguroTasaMensual = 0.9999m,
                    CargosFijos = 999_999_999_999.99m,
                },
                null
            },
            { "tasa", p with { Tasa = JsonElement.Parse("0.2") }, "Tasa" },
            { "tasa nula", p with { Tasa = JsonElement.Parse("null") }, "Tasa" },
            { "sin id", p with { IdLineaVersion = null }, "IdLineaVersion" },
            { "id vacío", p with { IdLineaVersion = Guid.Empty }, "IdLineaVersion" },
            { "sin código", p with { Codigo = null }, "Codigo" },
            { "minúsculas", p with { Codigo = "micro" }, "Codigo" },
            { "solo guiones", p with { Codigo = "__" }, "Codigo" },
            { "código largo", p with { Codigo = new string('A', 21) }, "Codigo" },
            { "sin nombre", p with { Nombre = " " }, "Nombre" },
            { "nombre largo", p with { Nombre = new string('n', 121) }, "Nombre" },
            { "mínimo cero", p with { MontoMinimo = 0 }, "MontoMinimo" },
            { "tres decimales", p with { MontoMinimo = 1.001m }, "MontoMinimo" },
            { "máximo menor", p with { MontoMaximo = 499 }, "MontoMaximo" },
            { "máximo enorme", p with { MontoMaximo = 1_000_000_000_000m }, "MontoMaximo" },
            { "sin plazos", p with { Plazos = [] }, "Plazos" },
            { "plazo cero", p with { Plazos = [0] }, "Plazos" },
            { "plazo repetido", p with { Plazos = [6, 6] }, "Plazos" },
            { "sin palabras", p with { PalabrasClave = null }, "PalabrasClave" },
            { "palabra repetida", p with { PalabrasClave = ["a", "A"] }, "PalabrasClave" },
            { "palabra vacía", p with { PalabrasClave = [" "] }, "PalabrasClave" },
            { "palabra larga", p with { PalabrasClave = [new string('p', 61)] }, "PalabrasClave" },
            { "requisito largo", p with { Requisitos = [new string('r', 201)] }, "Requisitos" },
            { "afiliación vacía", p with { RequisitosAfiliacion = [string.Empty] }, "RequisitosAfiliacion" },
            { "seguro entero", p with { SeguroTasaMensual = 1 }, "SeguroTasaMensual" },
            { "seguro cinco decimales", p with { SeguroTasaMensual = 0.00001m }, "SeguroTasaMensual" },
            { "cargos negativos", p with { CargosFijos = -1 }, "CargosFijos" },
        };
        return datos;
    }

    [Fact]
    public async Task Las_consultas_devuelven_solo_lo_vigente_ordenado_por_codigo()
    {
        var retirada = Datos.Version("AAA");
        retirada.Retirar();
        _repositorio.Sembrar(retirada);
        _repositorio.Sembrar(Datos.Version("MICRO"));
        _repositorio.Sembrar(Datos.Version("CONSUMO"));

        var todas = await new ObtenerLineasVigentesManejador(_repositorio).HandleAsync(new(), Cancelacion);
        var una = await new ObtenerLineaManejador(_repositorio).HandleAsync(new("MICRO"), Cancelacion);
        var condiciones = await new ValidarCondicionesManejador(_repositorio).HandleAsync(
            new("MICRO", 1, null),
            Cancelacion
        );
        var requisitos = await new ConsultarRequisitosManejador(_repositorio).HandleAsync(
            new("MICRO", CondicionSocio.NoSocio),
            Cancelacion
        );

        todas.Valor.Select(l => l.Codigo).Should().Equal("CONSUMO", "MICRO");
        una.Valor.Codigo.Should().Be("MICRO");
        condiciones.Valor.Motivo.Should().StartWith("El monto");
        requisitos.Valor.Should().HaveCount(3);
    }

    [Fact]
    public async Task A8_una_linea_no_vigente_es_404_en_las_tres_consultas()
    {
        Result[] resultados =
        [
            await new ObtenerLineaManejador(_repositorio).HandleAsync(new("NADA"), Cancelacion),
            await new ValidarCondicionesManejador(_repositorio).HandleAsync(new("NADA", 1, null), Cancelacion),
            await new ConsultarRequisitosManejador(_repositorio).HandleAsync(
                new("NADA", CondicionSocio.Socio),
                Cancelacion
            ),
        ];

        resultados
            .Should()
            .AllSatisfy(r =>
                (r.Error.Codigo, r.Error.Tipo).Should().Be(("MS08.LINEA_NO_VIGENTE", TipoError.NoEncontrado))
            );
    }

    [Fact]
    public async Task Publicar_copia_la_tasa_y_la_segunda_version_deja_una_sola_vigente()
    {
        _repositorio.ConTasa("MICRO", 0.16m);

        var primera = await PublicarAsync(Datos.Peticion());
        var segunda = await PublicarAsync(Datos.Peticion() with { Nombre = "Micro 2" });

        (primera.Valor.Version, primera.Valor.Tasa).Should().Be(("v1", 0.16m));
        segunda.Valor.Version.Should().Be("v2");
        _repositorio.Versiones.Where(v => v.Vigente).Should().ContainSingle().Which.Nombre.Should().Be("Micro 2");
        _repositorio.Lineas.Should().ContainSingle();
        _repositorio.Tasas.Single().Revision.Should().Be(2);
        var evento = _publicador.Eventos.OfType<CatalogoPublicado>().Last();
        (evento.Codigo, evento.IdLineaVersion, evento.Version, evento.Tasa)
            .Should()
            .Be(("MICRO", segunda.Valor.IdLineaVersion, "v2", 0.16m));
        _publicador.Eventos.Should().HaveCount(2);
    }

    [Fact]
    public async Task Repetir_el_identificador_devuelve_lo_mismo_y_con_otros_datos_es_409()
    {
        _repositorio.ConTasa("MICRO", 0.16m);
        var peticion = Datos.Peticion();
        var primera = await PublicarAsync(peticion);

        var repetida = await PublicarAsync(peticion);
        var distinta = await PublicarAsync(peticion with { Nombre = "Otra" });
        var ajena = await PublicarAsync(peticion, Guid.NewGuid());

        JsonSerializer.Serialize(repetida.Valor).Should().Be(JsonSerializer.Serialize(primera.Valor));
        distinta.Error.Codigo.Should().Be("MS08.LINEA_EXISTENTE");
        ajena.Error.Codigo.Should().Be("MS08.LINEA_EXISTENTE");
        _repositorio.Guardados.Should().Be(1);
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Fact]
    public async Task Sin_tasa_aprobada_es_409_y_dice_que_parametro_falta()
    {
        var resultado = await PublicarAsync(Datos.Peticion("MICRO_AGRO"));

        (resultado.Error.Codigo, resultado.Error.Tipo).Should().Be(("MS08.SIN_TASA", TipoError.Conflicto));
        resultado.Error.Mensaje.Should().Contain("«tasaMicroAgro»");
        _repositorio.Guardados.Should().Be(0);
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Dos_codigos_que_normalizan_igual_no_conviven()
    {
        _repositorio.ConTasa("MICROAGRO", 0.16m);
        await PublicarAsync(Datos.Peticion("MICRO_AGRO"));

        var resultado = await PublicarAsync(Datos.Peticion("MICROAGRO"));

        resultado.Error.Codigo.Should().Be("MS08.CODIGO_AMBIGUO");
        _repositorio.Versiones.Should().ContainSingle();
    }

    [Fact]
    public async Task Sin_colaborador_es_403()
    {
        var resultado = await PublicarAsync(Datos.Peticion(), Guid.Empty);

        (resultado.Error.Codigo, resultado.Error.Tipo).Should().Be(("MS08.SIN_COLABORADOR", TipoError.Prohibido));
    }

    [Fact]
    public async Task Si_otra_escritura_se_adelanta_reintenta_y_tras_tres_se_rinde_con_409()
    {
        _repositorio.ConTasa("MICRO", 0.16m);
        _repositorio.Choques.Enqueue(() => { });

        (await PublicarAsync(Datos.Peticion())).Exito.Should().BeTrue();

        for (var i = 0; i < 3; i++)
        {
            _repositorio.Choques.Enqueue(() => { });
        }

        var resultado = await PublicarAsync(Datos.Peticion());

        (resultado.Error.Codigo, resultado.Error.Tipo).Should().Be(("MS08.LINEA_CAMBIO", TipoError.Conflicto));
    }

    [Theory]
    [InlineData("tasaMicro", "16", "0.16")]
    [InlineData("tasaMicro", "15.60", "0.156")]
    [InlineData("tasaMicro", "0.01", "0.0001")]
    public async Task Una_tasa_publicada_genera_una_version_nueva_por_quien_aprobo(
        string clave,
        string valor,
        string fraccion
    )
    {
        var esperada = decimal.Parse(fraccion, System.Globalization.CultureInfo.InvariantCulture);
        _repositorio.Sembrar(Datos.Version(tasa: 0.2m));
        var evento = Valor(clave, valor);

        (await AplicarAsync(evento)).Valor.Should().BeTrue();

        var nueva = _repositorio.Versiones.Where(v => v.Vigente).Should().ContainSingle().Which;
        (nueva.Version, nueva.Tasa, nueva.PublicadoPor).Should().Be(("v2", esperada, evento.AprobadoPor));
        _publicador
            .Eventos.Should()
            .ContainSingle()
            .Which.Should()
            .BeOfType<CatalogoPublicado>()
            .Which.Tasa.Should()
            .Be(esperada);
    }

    [Fact]
    public async Task La_misma_tasa_o_una_linea_que_no_existe_solo_guardan_la_tasa()
    {
        _repositorio.Sembrar(Datos.Version(tasa: 0.16m));

        await AplicarAsync(Valor("tasaMicro", "16"));
        await AplicarAsync(Valor("tasaConsumo", "14"));

        _repositorio.Versiones.Should().ContainSingle();
        _repositorio.Tasas.Select(t => (t.Clave, t.Tasa)).Should().Equal(("MICRO", 0.16m), ("CONSUMO", 0.14m));
        _publicador.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Un_evento_anterior_no_retrocede_la_tasa()
    {
        _repositorio.Sembrar(Datos.Version(tasa: 0.16m));
        await AplicarAsync(Valor("tasaMicro", "17"));

        var resultado = await AplicarAsync(
            Valor("tasaMicro", "10") with
            {
                OcurridoEn = DateTimeOffset.UtcNow.AddDays(-1),
                Version = "v9",
            }
        );

        resultado.Valor.Should().BeFalse();
        _repositorio.Tasas.Single().Tasa.Should().Be(0.17m);
        _publicador.Eventos.Should().HaveCount(1);
    }

    [Fact]
    public async Task Una_tasa_con_guion_bajo_en_el_codigo_llega_a_su_linea()
    {
        _repositorio.Sembrar(Datos.Version("MICRO_AGRO"));

        await AplicarAsync(Valor("tasaMicroAgro", "18"));

        _repositorio.Versiones.Single(v => v.Vigente).Tasa.Should().Be(0.18m);
    }

    [Theory]
    [InlineData("horario")]
    [InlineData("tasa")]
    [InlineData("Tasa")]
    public async Task Otra_clave_se_ignora(string clave)
    {
        (await AplicarAsync(Valor(clave, "abc"))).Valor.Should().BeFalse();

        _repositorio.Tasas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("16,5")]
    [InlineData("-1")]
    [InlineData("100")]
    [InlineData(" ")]
    public async Task Un_valor_que_no_es_tasa_es_un_error(string valor)
    {
        (await AplicarAsync(Valor("tasaMicro", valor))).Error.Codigo.Should().Be("MS08.TASA_NO_VALIDA");

        _repositorio.Tasas.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Peticiones))]
    public void El_validador_de_publicacion(string caso, PublicarLineaPeticion peticion, string? campo)
    {
        var errores = new PublicarLineaValidador().Validate(peticion).Errors;

        errores.Select(e => e.PropertyName).Should().BeEquivalentTo(campo is null ? [] : new[] { campo }, caso);
    }

    private static ValorPublicado Valor(string clave, string valor) =>
        new(Guid.NewGuid(), clave, valor, "v1", Guid.NewGuid(), Guid.NewGuid());

    private async Task<Result<bool>> AplicarAsync(ValorPublicado valor)
    {
        var resultado = await new AplicarTasaManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
            new(valor),
            Cancelacion
        );
        _repositorio.Confirmar();
        return resultado;
    }

    private Task<Result<LineaDto>> PublicarAsync(PublicarLineaPeticion peticion, Guid? por = null) =>
        new PublicarLineaManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
            new(peticion, por ?? Datos.Productos),
            Cancelacion
        );
}
