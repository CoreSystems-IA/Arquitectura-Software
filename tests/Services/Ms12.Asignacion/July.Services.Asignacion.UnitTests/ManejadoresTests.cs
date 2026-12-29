using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Features;
using July.Services.Asignacion.Features.AceptarAsignacion.V1;
using July.Services.Asignacion.Features.ConsultarRegla.V1;
using July.Services.Asignacion.Features.ListarAsignaciones.V1;
using July.Services.Asignacion.Features.ListarColaboradores.V1;
using July.Services.Asignacion.Features.MarcarDisponibilidad.V1;
using July.Services.Asignacion.Features.ProcesarAsignacion.V1;
using July.Services.Asignacion.Features.PublicarRegla.V1;
using July.Services.Asignacion.Features.ReasignarLead.V1;
using July.Services.Asignacion.Features.RecibirEvento.V1;
using July.Services.Asignacion.Features.RegistrarColaborador.V1;
using July.Services.Asignacion.Models;
using July.Services.Asignacion.TestShared;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using Microsoft.Extensions.Options;

namespace July.Services.Asignacion.UnitTests;

public sealed class ManejadoresTests
{
    private readonly AsignacionesEnMemoria _e = new();
    private readonly RelojFijo _reloj = new(Datos.Ahora);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cualquier_evento_crea_la_fila_en_cualquier_orden_y_repetido_no_cambia()
    {
        var lead = Guid.NewGuid();
        var sincronizado = Datos.Sincronizado(lead);

        await RecibirAsync(new CitaReservada(Guid.NewGuid(), lead, Datos.Agencia, Datos.Ahora));
        await RecibirAsync(sincronizado);
        await RecibirAsync(sincronizado);
        await RecibirAsync(
            new CitaReprogramada(Guid.NewGuid(), lead, Datos.OtraAgencia, Datos.Ahora)
            {
                OcurridoEn = DateTimeOffset.MaxValue,
            }
        );

        var fila = _e.Filas.Should().ContainSingle().Which;
        (fila.Linea, fila.Agencia, fila.IdProspecto)
            .Should()
            .Be((Datos.Linea, Datos.OtraAgencia, (Guid?)sincronizado.IdProspecto));
    }

    [Fact]
    public async Task A3_la_sincronizacion_fallida_tambien_activa_y_el_cierre_libera()
    {
        var lead = Guid.NewGuid();
        var cerrado = Guid.NewGuid();

        await RecibirAsync(
            new SincronizacionFallida(lead, Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, EstadoLead.Precalificado)
        );
        await RecibirAsync(
            new LeadCerrado(cerrado, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), EstadoLead.Perdido)
        );
        await RecibirAsync(Datos.Sincronizado(cerrado));

        _e.Filas.Single(f => f.IdLead == lead).Linea.Should().Be(Datos.Linea);
        _e.Filas.Single(f => f.IdLead == cerrado).Estado.Should().Be(EstadoAsignacion.Cerrado);
        await ((Func<Task>)(() => RecibirAsync(new LeadAsignado(lead, lead, lead, lead, lead, Datos.Ahora))))
            .Should()
            .ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Pasos_15_a_17_asigna_publica_y_avisa_sin_datos_del_prospecto()
    {
        var regla = Publicada();
        var asesor = Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();

        (await ProcesarAsync(lead)).Should().BeTrue();
        (await ProcesarAsync(lead)).Should().BeFalse();

        var evento = _e.Eventos.OfType<AsesorAsignado>().Should().ContainSingle().Which;
        (evento.IdAsesor, evento.IdRegla, evento.VenceEn)
            .Should()
            .Be((asesor.IdColaborador, regla.IdRegla, _reloj.Ahora.AddMinutes(120)));
        var aviso = _e.Avisos.Should().ContainSingle().Which;
        aviso.IdColaboradorDestino.Should().Be(asesor.IdColaborador);
        aviso.Contenido.Should().Contain(lead.ToString()).And.Contain("antes del");
    }

    [Theory]
    [InlineData(false, "no hay reglas")]
    [InlineData(true, "no hay asesor")]
    public async Task Sin_regla_o_sin_candidato_queda_SIN_ASESOR_avisa_una_vez_y_luego_se_recoge(
        bool conRegla,
        string motivo
    )
    {
        if (conRegla)
        {
            Publicada();
        }

        Sembrar(Datos.Asesor(disponible: false));
        var lead = await EsperandoAsync();

        await ProcesarAsync(lead);
        _reloj.Ahora += Models.Asignacion.Reintento;
        await ProcesarAsync(lead);

        _e.Filas.Single().Estado.Should().Be(EstadoAsignacion.SinAsesor);
        var aviso = _e.Avisos.Should().ContainSingle().Which;
        aviso.RolDestino.Should().Be(RolColaborador.JefeComercial);
        aviso.Contenido.Should().Contain(motivo);

        if (!conRegla)
        {
            Publicada();
        }

        Sembrar(Datos.Asesor());
        _reloj.Ahora += Models.Asignacion.Reintento;
        await ProcesarAsync(lead);
        _e.Filas.Single().Estado.Should().Be(EstadoAsignacion.Asignado);
    }

    [Fact]
    public async Task A4_al_vencer_reasigna_sin_el_anterior_y_avisa_al_jefe()
    {
        Publicada();
        var primero = Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();
        await ProcesarAsync(lead);
        var segundo = Sembrar(Datos.Asesor(Datos.OtraAgencia));
        _e.Eventos.Clear();
        _reloj.Ahora += TimeSpan.FromMinutes(120);

        (await ProcesarAsync(lead)).Should().BeTrue();

        _e.Eventos.OfType<PlazoAtencionVencido>().Should().ContainSingle(p => p.IdAsesor == primero.IdColaborador);
        _e.Eventos.OfType<AsesorAsignado>().Should().ContainSingle(a => a.IdAsesor == segundo.IdColaborador);
        _e.Avisos.Should()
            .Contain(a => a.RolDestino == RolColaborador.JefeComercial && a.Contenido.Contains("reasignó"));
    }

    [Fact]
    public async Task Al_vencer_sin_otro_candidato_queda_SIN_ASESOR()
    {
        Publicada();
        Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();
        await ProcesarAsync(lead);
        _reloj.Ahora += TimeSpan.FromMinutes(120);

        await ProcesarAsync(lead);

        _e.Filas.Single().Estado.Should().Be(EstadoAsignacion.SinAsesor);
        _e.Avisos.Should().Contain(a => a.Contenido.Contains("quedó sin asignar"));
    }

    [Fact]
    public async Task Un_choque_se_reintenta_y_agotados_los_intentos_queda_para_despues()
    {
        Publicada();
        Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();
        _e.Choques = ProcesarAsignacionManejador.Intentos;

        (await ProcesarAsync(lead)).Should().BeFalse();

        _e.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Pasos_18_y_19_solo_el_asignado_acepta_una_vez_y_dentro_del_plazo()
    {
        var regla = Publicada();
        var asesor = Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();
        await ProcesarAsync(lead);
        _e.Eventos.Clear();

        (await AceptarAsync(lead, Guid.NewGuid())).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await AceptarAsync(Guid.NewGuid(), asesor.IdColaborador)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await AceptarAsync(lead, asesor.IdColaborador)).Valor.Estado.Should().Be(EstadoAsignacion.EnGestion);
        (await AceptarAsync(lead, asesor.IdColaborador)).Valor.Estado.Should().Be(EstadoAsignacion.EnGestion);

        var evento = _e.Eventos.Should().ContainSingle().Which.Should().BeOfType<AsignacionAceptada>().Which;
        (evento.IdAsesor, evento.IdRegla, evento.FechaAsignacion)
            .Should()
            .Be((asesor.IdColaborador, (Guid?)regla.IdRegla, (DateTimeOffset?)Datos.Ahora));
    }

    [Fact]
    public async Task Vencido_el_plazo_aceptar_es_409()
    {
        Publicada();
        var asesor = Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();
        await ProcesarAsync(lead);
        _reloj.Ahora += TimeSpan.FromMinutes(120);

        (await AceptarAsync(lead, asesor.IdColaborador)).Error.Tipo.Should().Be(TipoError.Conflicto);
    }

    [Fact]
    public async Task El_jefe_reasigna_una_vez_y_sin_candidato_no_cambia_nada()
    {
        Publicada();
        var primero = Sembrar(Datos.Asesor());
        var lead = await EsperandoAsync();
        await ProcesarAsync(lead);

        (await ReasignarAsync(lead, primero.IdColaborador)).Error.Codigo.Should().Be("MS12.SIN_CANDIDATO");
        _e.Filas.Single().IdAsesor.Should().Be(primero.IdColaborador);

        var segundo = Sembrar(Datos.Asesor());
        _e.Eventos.Clear();
        (await ReasignarAsync(lead, primero.IdColaborador)).Valor.IdAsesor.Should().Be(segundo.IdColaborador);
        (await ReasignarAsync(lead, primero.IdColaborador)).Valor.IdAsesor.Should().Be(segundo.IdColaborador);
        _e.Eventos.OfType<AsesorAsignado>().Should().ContainSingle();
    }

    [Fact]
    public async Task Reasignar_rechaza_lo_inexistente_en_espera_cerrado_o_sin_regla()
    {
        var lead = await EsperandoAsync();

        (await ReasignarAsync(Guid.NewGuid(), null)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await ReasignarAsync(lead, null)).Error.Codigo.Should().Be("MS12.ASIGNACION_NO_REASIGNABLE");
        _e.Filas.Single().QuedarSinAsesor(Datos.Ahora);
        (await ReasignarAsync(lead, null)).Error.Codigo.Should().Be("MS12.SIN_REGLA");
        _e.Filas.Single().Cerrar();
        (await ReasignarAsync(lead, null)).Error.Codigo.Should().Be("MS12.ASIGNACION_NO_REASIGNABLE");
    }

    [Fact]
    public async Task El_asesor_ve_sus_leads_y_el_jefe_todos()
    {
        Publicada();
        var asesor = Sembrar(Datos.Asesor());
        var asignado = await EsperandoAsync();
        await ProcesarAsync(asignado);
        await EsperandoAsync();
        var manejador = new ListarAsignacionesManejador(_e);

        var todos = await manejador.HandleAsync(new(null, null), Cancelacion);
        var suyos = await manejador.HandleAsync(new(null, asesor.IdColaborador), Cancelacion);
        var enEspera = await manejador.HandleAsync(new(EstadoAsignacion.EnEspera, null), Cancelacion);

        todos.Valor.Should().HaveCount(2);
        suyos.Valor.Should().ContainSingle().Which.VenceEn.Should().NotBeNull();
        enEspera.Valor.Should().ContainSingle();
    }

    [Fact]
    public async Task El_perfil_se_guarda_se_repite_y_protege_el_correo_y_el_rol()
    {
        var id = Guid.NewGuid();
        var alta = Perfil(RolColaborador.Asesor, [Datos.Linea]);

        var primero = await RegistrarAsync(id, alta);
        var repetido = await RegistrarAsync(id, alta);

        repetido.Valor.Should().BeEquivalentTo(primero.Valor);
        (primero.Valor.Disponible, primero.Valor.Lineas!.Single()).Should().Be((false, Datos.Linea));
        _e.Colaboradores.Should().ContainSingle();
        (await RegistrarAsync(Guid.NewGuid(), alta)).Error.Codigo.Should().Be("MS12.CORREO_EN_USO");
        (await RegistrarAsync(id, Perfil(RolColaborador.Marketing, null)))
            .Error.Codigo.Should()
            .Be("MS12.ROL_DE_ASESOR");
        (await RegistrarAsync(Guid.Empty, alta)).Error.Tipo.Should().Be(TipoError.Validacion);
        _e.Choques = 3;
        (await RegistrarAsync(id, alta)).Error.Codigo.Should().Be("MS12.COLABORADOR_CAMBIO");
    }

    [Theory]
    [InlineData(null, RolColaborador.Marketing, null, "a@prueba.test", 0)]
    [InlineData("N", null, null, "a@prueba.test", 0)]
    [InlineData("N", RolColaborador.Marketing, null, "no-es-correo", 0)]
    [InlineData("N", RolColaborador.Agencia, null, "a@prueba.test", 0)]
    [InlineData("N", RolColaborador.Asesor, "A", "a@prueba.test", 0)]
    [InlineData("N", RolColaborador.Marketing, null, "a@prueba.test", 1)]
    [InlineData("N", RolColaborador.Marketing, "AGENCIA-LARGA", "a@prueba.test", 0)]
    public void El_perfil_invalido_no_pasa_el_validador(
        string? nombre,
        RolColaborador? rol,
        string? agencia,
        string correo,
        int lineas
    ) =>
        new RegistrarColaboradorValidador()
            .Validate(
                new RegistrarColaboradorPeticion(nombre, rol, agencia, correo, [.. Enumerable.Repeat("M", lineas)])
            )
            .IsValid.Should()
            .BeFalse();

    [Fact]
    public async Task La_disponibilidad_la_marca_el_asesor_registrado()
    {
        var asesor = Sembrar(Datos.Asesor(disponible: false));
        var manejador = new MarcarDisponibilidadManejador(_e);

        var marcada = await manejador.HandleAsync(new(asesor.IdColaborador, true), Cancelacion);
        var version = asesor.Version;
        await manejador.HandleAsync(new(asesor.IdColaborador, true), Cancelacion);
        var ajeno = await manejador.HandleAsync(new(Guid.NewGuid(), true), Cancelacion);
        _e.Choques = 3;
        _e.AlChocar = () => asesor.MarcarDisponibilidad(true);
        var choque = await manejador.HandleAsync(new(asesor.IdColaborador, false), Cancelacion);

        marcada.Valor.Disponible.Should().BeTrue();
        ajeno.Error.Tipo.Should().Be(TipoError.NoEncontrado);
        choque.Error.Tipo.Should().Be(TipoError.Conflicto);
        asesor.Version.Should().BeGreaterThan(version);
    }

    [Fact]
    public async Task La_lista_de_colaboradores_lleva_la_carga_solo_de_los_asesores()
    {
        Publicada();
        Sembrar(Datos.Asesor());
        await ProcesarAsync(await EsperandoAsync());
        await RegistrarAsync(Guid.NewGuid(), Perfil(RolColaborador.Marketing, null));

        var filas = await new ListarColaboradoresManejador(_e, _e).HandleAsync(new(null), Cancelacion);

        filas.Valor.Select(c => c.CargaActual).Should().BeEquivalentTo(new int?[] { 1, null });
    }

    [Fact]
    public async Task Publicar_la_regla_deja_una_vigente_y_repetir_devuelve_lo_mismo()
    {
        var publicar = new PublicarReglaManejador(_e, _reloj);
        var consultar = new ObtenerReglaVigenteManejador(_e);
        var peticion = new PublicarReglaPeticion(Guid.NewGuid(), Datos.Parametros());

        (await consultar.HandleAsync(new(), Cancelacion)).Error.Codigo.Should().Be("MS12.SIN_REGLA");
        var primera = await publicar.HandleAsync(new(peticion, Datos.Jefe), Cancelacion);
        var repetida = await publicar.HandleAsync(new(peticion, Datos.Jefe), Cancelacion);
        var otra = await publicar.HandleAsync(
            new(peticion with { Parametros = Datos.Parametros("1") }, Datos.Jefe),
            Cancelacion
        );
        var segunda = await publicar.HandleAsync(
            new(peticion with { IdRegla = Guid.NewGuid() }, Datos.Jefe),
            Cancelacion
        );
        var anonima = await publicar.HandleAsync(new(peticion, Guid.Empty), Cancelacion);

        repetida.Valor.IdRegla.Should().Be(primera.Valor.IdRegla);
        otra.Error.Codigo.Should().Be("MS12.REGLA_EXISTENTE");
        anonima.Error.Tipo.Should().Be(TipoError.Prohibido);
        _e.Reglas.Where(r => r.Vigente).Should().ContainSingle().Which.IdRegla.Should().Be(segunda.Valor.IdRegla);
    }

    private static RegistrarColaboradorPeticion Perfil(RolColaborador rol, string[]? lineas) =>
        new(Datos.Nombre, rol, Datos.Agencia, Datos.Correo, lineas);

    private Models.ReglaNegocio Publicada()
    {
        var regla = Datos.Regla();
        _e.Reglas.Add(regla);
        return regla;
    }

    private AsesorComercial Sembrar(AsesorComercial asesor)
    {
        _e.Colaboradores.Add(asesor);
        return asesor;
    }

    /// <summary>Un lead activado y con cita: listo para asignarse.</summary>
    private async Task<Guid> EsperandoAsync()
    {
        var lead = Guid.NewGuid();
        await RecibirAsync(Datos.Sincronizado(lead));
        await RecibirAsync(new CitaReservada(Guid.NewGuid(), lead, Datos.Agencia, Datos.Ahora));
        return lead;
    }

    private Task<Result<bool>> RecibirAsync(July.BuildingBlocks.Core.Messaging.IntegrationEvent evento) =>
        new RecibirEventoManejador(_e, _e, _reloj, Options.Create(new OpcionesAsignacion())).HandleAsync(
            new(evento),
            Cancelacion
        );

    private Asignador Asignador() => new(_e, _e, _e);

    private async Task<bool> ProcesarAsync(Guid lead) =>
        (
            await new ProcesarAsignacionManejador(_e, _e, Asignador(), _e, _reloj).HandleAsync(new(lead), Cancelacion)
        ).Valor;

    private Task<Result<Dtos.V1.AsignacionDto>> AceptarAsync(Guid lead, Guid asesor) =>
        new AceptarAsignacionManejador(_e, _e, _reloj).HandleAsync(new(lead, asesor), Cancelacion);

    private Task<Result<Dtos.V1.AsignacionDto>> ReasignarAsync(Guid lead, Guid? actual) =>
        new ReasignarLeadManejador(_e, _e, Asignador(), _reloj).HandleAsync(new(lead, actual), Cancelacion);

    private Task<Result<Dtos.V1.ColaboradorDto>> RegistrarAsync(Guid id, RegistrarColaboradorPeticion peticion) =>
        new RegistrarColaboradorManejador(_e, Datos.Cifrador()).HandleAsync(new(id, peticion), Cancelacion);
}
