using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Features.AprobarCambio.V1;
using July.Services.Conversaciones.Features.ConsultarParametro.V1;
using July.Services.Conversaciones.Features.ProponerCambio.V1;
using July.Services.Conversaciones.Features.RechazarCambio.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>CU-08 flujo 2, pasos 1p a 12p y 9q a 12q.</summary>
public sealed class ParametroTests
{
    private readonly ParametrosEnMemoria _repositorio = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _area = Guid.NewGuid();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Proponer_deja_pendiente_y_avisa_al_area_sin_cambiar_lo_vigente()
    {
        var id = Guid.NewGuid();

        var propuesta = (await ProponerAsync(id, "tasaConsumo", "16")).Valor;

        propuesta.Version.Should().Be("v1");
        propuesta.Vigente.Should().BeFalse();
        propuesta.AprobadoPor.Should().BeNull();
        var consulta = await ConsultarAsync("tasaConsumo");
        consulta.Vigente.Should().BeNull();
        consulta.Pendientes.Should().ContainSingle(p => p.IdParametro == id);
        var aviso = _publicador.Avisos.Should().ContainSingle().Which;
        aviso.RolDestino.Should().Be(RolColaborador.ProductosCredito);
        aviso.Contenido.Should().Contain(id.ToString()).And.Contain("tasaConsumo").And.Contain("16");
        _publicador.Eventos.OfType<ValorPublicado>().Should().BeEmpty();
    }

    [Fact]
    public async Task Repetir_la_propuesta_no_avisa_dos_veces_y_con_otros_datos_es_conflicto()
    {
        var id = Guid.NewGuid();
        var primera = (await ProponerAsync(id, "horario", "8 a 17")).Valor;

        (await ProponerAsync(id, "horario", "8 a 17")).Valor.Should().Be(primera);
        var otroValor = await ProponerAsync(id, "horario", "9 a 17");
        var otraClave = await ProponerAsync(id, "plazo", "8 a 17");
        var otroAutor = await ProponerAsync(id, "horario", "8 a 17", Guid.NewGuid());

        foreach (var repetida in new[] { otroValor, otraClave, otroAutor })
        {
            repetida.Error.Codigo.Should().Be("MS02.PARAMETRO_EXISTENTE");
        }

        _publicador.Avisos.Should().ContainSingle();
    }

    [Fact]
    public async Task Si_otra_propuesta_toma_la_version_se_reintenta_con_la_siguiente()
    {
        _repositorio.GanaOtro = p =>
            Parametro.Proponer(Guid.NewGuid(), p.Clave, "17", p.Version, _admin, DateTimeOffset.UtcNow);

        var propuesta = await ProponerAsync(Guid.NewGuid(), "plazo", "24");

        propuesta.Valor.Version.Should().Be("v2");
    }

    [Fact]
    public async Task Aprobar_hace_vigente_publica_el_valor_y_avisa_a_quien_propuso()
    {
        var anterior = await PublicadaAsync("plazo", "24");
        var propuesta = (await ProponerAsync(Guid.NewGuid(), "plazo", "36")).Valor;
        _publicador.Eventos.Clear();

        var aprobada = (await AprobarAsync(propuesta.IdParametro, _area)).Valor;
        var repetida = await AprobarAsync(propuesta.IdParametro, _area);

        aprobada.Vigente.Should().BeTrue();
        aprobada.AprobadoPor.Should().Be(_area);
        repetida.Valor.Should().Be(aprobada);
        (await ConsultarAsync("plazo")).Vigente!.Valor.Should().Be("36");
        _repositorio.Parametros.Should().Contain(p => p.IdParametro == anterior.IdParametro && p.Valor == "24");
        var evento = _publicador.Eventos.OfType<ValorPublicado>().Should().ContainSingle().Which;
        evento
            .Should()
            .BeEquivalentTo(
                new
                {
                    propuesta.IdParametro,
                    Clave = "plazo",
                    Valor = "36",
                    Version = "v2",
                    PublicadoPor = _admin,
                    AprobadoPor = _area,
                    ClaveEnrutamiento = "ms02.valor-publicado",
                }
            );
        _publicador.Avisos.Should().ContainSingle().Which.IdColaboradorDestino.Should().Be(_admin);
    }

    [Fact]
    public async Task Aprobar_rechaza_a_quien_propuso_lo_inexistente_y_lo_ya_aprobado()
    {
        var propuesta = (await ProponerAsync(Guid.NewGuid(), "plazo", "24")).Valor;

        (await AprobarAsync(propuesta.IdParametro, _admin)).Error.Codigo.Should().Be("MS02.MISMA_PERSONA");
        (await AprobarAsync(Guid.NewGuid(), _area)).Error.Codigo.Should().Be("MS02.PARAMETRO_NO_ENCONTRADO");
        (await AprobarAsync(propuesta.IdParametro, Guid.Empty)).Error.Codigo.Should().Be("MS02.SIN_COLABORADOR");
        await AprobarAsync(propuesta.IdParametro, _area);
        (await AprobarAsync(propuesta.IdParametro, Guid.NewGuid()))
            .Error.Codigo.Should()
            .Be("MS02.PARAMETRO_YA_APROBADO");
        _publicador.Eventos.OfType<ValorPublicado>().Should().ContainSingle();
    }

    [Theory]
    [InlineData("misma", null)]
    [InlineData("borrada", "MS02.PARAMETRO_NO_ENCONTRADO")]
    [InlineData("otra", "MS02.PARAMETRO_CAMBIO")]
    public async Task Si_aprobar_pierde_la_carrera_responde_segun_quien_gano(string gano, string? error)
    {
        var propuesta = (await ProponerAsync(Guid.NewGuid(), "plazo", "24")).Valor;
        _repositorio.GanaOtro = p =>
            gano switch
            {
                "borrada" => null,
                "misma" => p,
                _ => Copia(p),
            };

        var resultado = await AprobarAsync(propuesta.IdParametro, _area);

        (resultado.Exito ? null : resultado.Error.Codigo).Should().Be(error);
    }

    [Fact]
    public async Task Rechazar_borra_la_propuesta_conserva_el_valor_y_avisa()
    {
        await PublicadaAsync("plazo", "24");
        var propuesta = (await ProponerAsync(Guid.NewGuid(), "plazo", "36")).Valor;
        _publicador.Eventos.Clear();

        var rechazada = await RechazarAsync(propuesta.IdParametro, _area);

        rechazada.Exito.Should().BeTrue();
        var consulta = await ConsultarAsync("plazo");
        consulta.Vigente!.Valor.Should().Be("24");
        consulta.Pendientes.Should().BeEmpty();
        _publicador.Avisos.Should().ContainSingle().Which.IdColaboradorDestino.Should().Be(_admin);
        _publicador.Eventos.OfType<ValorPublicado>().Should().BeEmpty();
        (await RechazarAsync(propuesta.IdParametro, _area)).Error.Codigo.Should().Be("MS02.PARAMETRO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task Rechazar_no_descarta_lo_aprobado_ni_admite_un_token_sin_colaborador()
    {
        var aprobada = await PublicadaAsync("plazo", "24");

        (await RechazarAsync(aprobada.IdParametro, _area)).Error.Codigo.Should().Be("MS02.PARAMETRO_YA_APROBADO");
        (await RechazarAsync(aprobada.IdParametro, Guid.Empty)).Error.Codigo.Should().Be("MS02.SIN_COLABORADOR");
        (await ProponerAsync(Guid.NewGuid(), "plazo", "1", Guid.Empty))
            .Error.Codigo.Should()
            .Be("MS02.SIN_COLABORADOR");
    }

    [Theory]
    [InlineData(true, "MS02.PARAMETRO_NO_ENCONTRADO")]
    [InlineData(false, "MS02.PARAMETRO_YA_APROBADO")]
    public async Task Si_rechazar_pierde_la_carrera_responde_segun_quien_gano(bool borrada, string error)
    {
        var propuesta = (await ProponerAsync(Guid.NewGuid(), "plazo", "24")).Valor;
        _repositorio.GanaOtro = p =>
        {
            if (borrada)
            {
                return null;
            }

            p.Publicar(_area);
            return p;
        };

        (await RechazarAsync(propuesta.IdParametro, _area)).Error.Codigo.Should().Be(error);
    }

    [Fact]
    public void Solo_lo_pendiente_se_publica_o_se_descarta_y_nunca_por_quien_propuso()
    {
        var p = Parametro.Proponer(Guid.NewGuid(), "plazo", "24", "v1", _admin, DateTimeOffset.UtcNow);

        FluentActions.Invoking(() => p.Publicar(_admin)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => p.Publicar(Guid.Empty)).Should().Throw<InvalidOperationException>();
        p.Publicar(_area);
        FluentActions.Invoking(() => p.Publicar(_area)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(p.Descartar).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void La_version_sigue_a_la_mayor()
    {
        Parametro.SiguienteVersion([]).Should().Be("v1");
        Parametro.SiguienteVersion(["v2", "v10"]).Should().Be("v11");
    }

    [Theory]
    [InlineData("tasaConsumo", "16", true)]
    [InlineData("tasaConsumo", "15.60", true)]
    [InlineData("tasaConsumo", "99.99", true)]
    [InlineData("tasaConsumo", "0", false)]
    [InlineData("tasaConsumo", "100", false)]
    [InlineData("tasaConsumo", "15,60", false)]
    [InlineData("tasaConsumo", "15.601", false)]
    [InlineData("tasaConsumo", "16%", false)]
    [InlineData("tasaConsumo", "-1", false)]
    [InlineData("horario", "De 8 a 17", true)]
    [InlineData("horario", "", false)]
    [InlineData("horario", "  ", false)]
    [InlineData("horario", null, false)]
    [InlineData("horario", "{otro}", false)]
    [InlineData("horario", "cierra }", false)]
    [InlineData("Horario", "x", false)]
    [InlineData("1plazo", "x", false)]
    [InlineData("plazo-max", "x", false)]
    [InlineData("año", "x", false)]
    [InlineData("", "x", false)]
    [InlineData(null, "x", false)]
    [InlineData("nombre", "x", false)]
    [InlineData("fechaCita", "x", false)]
    [InlineData("agencia", "x", false)]
    [InlineData("documentos", "x", false)]
    public void El_validador_de_la_propuesta(string? clave, string? valor, bool valida)
    {
        var resultado = new ProponerCambioValidador().Validate(
            new ProponerCambioPeticion(Guid.NewGuid(), clave, valor)
        );

        resultado.IsValid.Should().Be(valida);
    }

    [Fact]
    public void El_validador_limita_los_largos_y_exige_el_identificador()
    {
        var validador = new ProponerCambioValidador();
        bool Vale(Guid? id, int clave, int valor) =>
            validador.Validate(new ProponerCambioPeticion(id, new('a', clave), new('x', valor))).IsValid;

        Vale(Guid.NewGuid(), 60, 200).Should().BeTrue();
        Vale(Guid.NewGuid(), 61, 1).Should().BeFalse();
        Vale(Guid.NewGuid(), 1, 201).Should().BeFalse();
        Vale(null, 1, 1).Should().BeFalse();
        Vale(Guid.Empty, 1, 1).Should().BeFalse();
    }

    private static Parametro Copia(Parametro p)
    {
        var otra = Parametro.Proponer(p.IdParametro, p.Clave, p.Valor, p.Version, p.PublicadoPor, p.PublicadoEn);
        otra.Publicar(Guid.NewGuid());
        return otra;
    }

    private Task<Result<ParametroDto>> ProponerAsync(Guid id, string clave, string valor, Guid? autor = null) =>
        new ProponerCambioManejador(_repositorio, _publicador, TimeProvider.System).HandleAsync(
            new(new(id, clave, valor), autor ?? _admin),
            Cancelacion
        );

    private Task<Result<ParametroDto>> AprobarAsync(Guid id, Guid aprobador) =>
        new AprobarCambioManejador(_repositorio, _publicador).HandleAsync(new(id, aprobador), Cancelacion);

    private Task<Result<ParametroDto>> RechazarAsync(Guid id, Guid aprobador) =>
        new RechazarCambioManejador(_repositorio, _publicador).HandleAsync(new(id, aprobador), Cancelacion);

    private async Task<ParametroConsultaDto> ConsultarAsync(string clave) =>
        (await new ConsultarParametroManejador(_repositorio).HandleAsync(new(clave), Cancelacion)).Valor;

    private async Task<ParametroDto> PublicadaAsync(string clave, string valor)
    {
        var propuesta = (await ProponerAsync(Guid.NewGuid(), clave, valor)).Valor;
        return (await AprobarAsync(propuesta.IdParametro, _area)).Valor;
    }
}
