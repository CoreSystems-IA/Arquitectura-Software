using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AceptarDerivacion.V1;
using July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;
using July.Services.Conversaciones.Features.ObtenerConversacion.V1;
using July.Services.Conversaciones.Features.ObtenerPlantillasVigentes.V1;
using July.Services.Conversaciones.Features.PublicarPlantilla.V1;
using July.Services.Conversaciones.Features.TraspasarLead.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

public sealed class ManejadoresTests
{
    private readonly ConversacionesEnMemoria _repositorio = new();
    private readonly ProspectosDoble _prospectos = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly Guid _asesor = Guid.NewGuid();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private Salida Salida => new(_publicador, _prospectos, Datos.Cifrador, TimeProvider.System);

    [Fact]
    public async Task Aceptar_traspasa_confirma_al_asesor_y_devuelve_historial_y_ficha()
    {
        var c = Sembrar(Pasos.Derivada);
        c.ProponerLinea("MICRO", "Capital");

        var resultado = await AceptarAsync(c.IdConversacion, _asesor);

        resultado.Valor.Estado.Should().Be(EstadoConversacion.Derivada);
        resultado.Valor.Ficha.Linea.Should().Be("MICRO");
        resultado.Valor.Historial.Should().ContainSingle().Which.Contenido.Should().Be("hola");
        c.IdAsesorAsignado.Should().Be(_asesor);
        _publicador.Avisos.Should().ContainSingle(a => a.IdColaboradorDestino == _asesor);
        _repositorio.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task Repetir_la_aceptacion_propia_no_cambia_y_otro_asesor_recibe_conflicto()
    {
        var c = Sembrar(Pasos.Derivada);
        await AceptarAsync(c.IdConversacion, _asesor);

        (await AceptarAsync(c.IdConversacion, _asesor)).Exito.Should().BeTrue();
        var ajeno = await AceptarAsync(c.IdConversacion, Guid.NewGuid());

        ajeno.Error.Codigo.Should().Be("MS02.CONVERSACION_NO_DERIVADA");
        _publicador.Avisos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(Pasos.Menu)]
    [InlineData(Pasos.Retirado)]
    public async Task Solo_se_acepta_una_derivacion_pendiente(string paso)
    {
        var c = Sembrar(paso);

        (await AceptarAsync(c.IdConversacion, _asesor)).Error.Tipo.Should().Be(TipoError.Conflicto);
    }

    [Fact]
    public async Task Aceptar_lo_que_no_existe_o_sin_identidad_es_no_encontrado_y_perder_la_carrera_conflicto()
    {
        var c = Sembrar(Pasos.Derivada);

        (await AceptarAsync(Guid.NewGuid(), _asesor)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await AceptarAsync(c.IdConversacion, Guid.Empty)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        _repositorio.Choca = true;
        (await AceptarAsync(c.IdConversacion, _asesor)).Error.Codigo.Should().Be("MS02.CONVERSACION_CAMBIO");
    }

    [Fact]
    public async Task Ver_la_conversacion_solo_si_espera_asesor_o_es_suya()
    {
        var pendiente = Sembrar(Pasos.Derivada);
        var normal = Sembrar(Pasos.Menu);
        var suya = Sembrar(Pasos.Menu);
        suya.Traspasar(_asesor);
        var ajena = Sembrar(Pasos.Menu);
        ajena.Traspasar(Guid.NewGuid());
        var manejador = new ObtenerConversacionManejador(_repositorio);

        foreach (
            var (id, visible) in new[]
            {
                (pendiente.IdConversacion, true),
                (suya.IdConversacion, true),
                (normal.IdConversacion, false),
                (ajena.IdConversacion, false),
                (Guid.NewGuid(), false),
            }
        )
        {
            (await manejador.HandleAsync(new(id, _asesor), Cancelacion)).Exito.Should().Be(visible);
        }
    }

    [Theory]
    [InlineData(TipoCanal.Whatsapp)]
    [InlineData(TipoCanal.Web)]
    public async Task El_asesor_asignado_escribe_por_el_canal_del_prospecto(TipoCanal canal)
    {
        var c = Sembrar(Pasos.Traspasada, canal);
        c.Traspasar(_asesor);

        var resultado = await EscribirAsync(c.IdConversacion, _asesor);

        resultado.Valor.Emisor.Should().Be(Emisor.Asesor);
        var enviado = _publicador.Enviados.Single();
        enviado.Contenido.Should().Be("Buenos días");
        if (canal == TipoCanal.Web)
        {
            enviado.HuellaSesion.Should().Be(Datos.Huella);
            enviado.TelefonoCifrado.Should().BeNull();
        }
        else
        {
            enviado.TelefonoCifrado.Should().NotContain(Datos.Telefono);
            Datos.Cifrador.Descifrar(Convert.FromBase64String(enviado.TelefonoCifrado!)).Should().Be(Datos.Telefono);
        }

        c.Historial[^1].IdColaboradorEmisor.Should().Be(_asesor);
    }

    [Fact]
    public async Task Escribir_sin_ser_el_asignado_sin_MS04_o_perdiendo_la_carrera_falla()
    {
        var c = Sembrar(Pasos.Traspasada);
        c.Traspasar(_asesor);

        (await EscribirAsync(c.IdConversacion, Guid.NewGuid())).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        (await EscribirAsync(Guid.NewGuid(), _asesor)).Error.Tipo.Should().Be(TipoError.NoEncontrado);
        _prospectos.Falla = new HttpRequestException("caído");
        (await EscribirAsync(c.IdConversacion, _asesor)).Error.Tipo.Should().Be(TipoError.Externo);
        _publicador.Enviados.Should().BeEmpty();
        _prospectos.Falla = null;
        _repositorio.Choca = true;
        (await EscribirAsync(c.IdConversacion, _asesor)).Error.Tipo.Should().Be(TipoError.Conflicto);
    }

    [Fact]
    public async Task La_asignacion_aceptada_traspasa_y_avisa_al_prospecto_y_al_asesor_una_sola_vez()
    {
        var c = Sembrar(Pasos.Registrado);
        var manejador = new TraspasarLeadManejador(_repositorio, Salida, _publicador);

        var primero = await manejador.HandleAsync(new(c.IdConversacion, _asesor), Cancelacion);
        var repetido = await manejador.HandleAsync(new(c.IdConversacion, _asesor), Cancelacion);

        primero.Valor.Should().BeTrue();
        repetido.Valor.Should().BeFalse();
        c.Estado.Should().Be(EstadoConversacion.Derivada);
        c.IdAsesorAsignado.Should().Be(_asesor);
        _publicador.Enviados.Should().ContainSingle().Which.Contenido.Should().Contain("asesor");
        _publicador.Avisos.Should().ContainSingle(a => a.IdColaboradorDestino == _asesor);
        _repositorio.Guardados.Should().Be(0);
    }

    [Fact]
    public async Task La_asignacion_de_una_conversacion_inexistente_falla()
    {
        var manejador = new TraspasarLeadManejador(_repositorio, Salida, _publicador);

        var resultado = await manejador.HandleAsync(new(Guid.NewGuid(), _asesor), Cancelacion);

        resultado.Error.Tipo.Should().Be(TipoError.NoEncontrado);
    }

    [Fact]
    public async Task Publicar_guarda_la_version_con_quien_la_publico_y_una_repetida_es_conflicto()
    {
        var plantillas = new PlantillasEnMemoria();
        var manejador = new PublicarPlantillaManejador(plantillas, TimeProvider.System);
        var peticion = new PublicarPlantillaPeticion(TipoPlantilla.Menu, null, "v2", "Menú", ["Uno"], null);

        var publicada = await manejador.HandleAsync(new(peticion, _asesor), Cancelacion);
        var vigentes = await new ObtenerPlantillasVigentesManejador(plantillas).HandleAsync(new(), Cancelacion);
        plantillas.VersionRepetida = true;
        var repetida = await manejador.HandleAsync(new(peticion, _asesor), Cancelacion);

        publicada.Valor.Version.Should().Be("v2");
        plantillas.Plantillas[^1].PublicadoPor.Should().Be(_asesor);
        vigentes.Valor.Should().Contain(p => p.IdPlantilla == publicada.Valor.IdPlantilla);
        repetida.Error.Codigo.Should().Be("MS02.VERSION_EXISTENTE");
    }

    [Fact]
    public async Task Publicar_sin_un_colaborador_identificado_se_rechaza_sin_guardar()
    {
        var plantillas = new PlantillasEnMemoria();
        var antes = plantillas.Plantillas.Count;
        var peticion = new PublicarPlantillaPeticion(TipoPlantilla.Menu, null, "v2", "Menú", ["Uno"], null);

        var resultado = await new PublicarPlantillaManejador(plantillas, TimeProvider.System).HandleAsync(
            new(peticion, Guid.Empty),
            Cancelacion
        );

        resultado.Error.Codigo.Should().Be("MS02.SIN_COLABORADOR");
        plantillas.Plantillas.Should().HaveCount(antes);
    }

    [Fact]
    public async Task Repetir_el_mensaje_del_asesor_lo_devuelve_sin_enviarlo_otra_vez_aunque_MS04_este_caido()
    {
        var c = Sembrar(Pasos.Derivada);
        c.Traspasar(_asesor);
        var id = Guid.NewGuid();

        var primero = await EscribirAsync(c.IdConversacion, _asesor, id);
        _prospectos.Falla = new HttpRequestException("caído");
        var segundo = await EscribirAsync(c.IdConversacion, _asesor, id);

        primero.Valor.IdMensaje.Should().Be(id);
        segundo.Valor.Should().BeEquivalentTo(primero.Valor);
        _publicador.Enviados.Should().ContainSingle().Which.IdMensaje.Should().Be(id);
        _repositorio.Guardados.Should().Be(1);
    }

    [Fact]
    public async Task El_identificador_de_un_mensaje_de_otra_conversacion_o_de_otro_emisor_es_conflicto()
    {
        var c = Sembrar(Pasos.Derivada);
        c.Traspasar(_asesor);
        var otra = Sembrar(Pasos.Derivada);
        otra.Traspasar(_asesor);
        var id = Guid.NewGuid();
        await EscribirAsync(c.IdConversacion, _asesor, id);

        var ajena = await EscribirAsync(otra.IdConversacion, _asesor, id);
        var delProspecto = await EscribirAsync(c.IdConversacion, _asesor, c.Historial[0].IdMensaje);

        ajena.Error.Codigo.Should().Be("MS02.MENSAJE_EXISTENTE");
        delProspecto.Error.Codigo.Should().Be("MS02.MENSAJE_EXISTENTE");
        _publicador.Enviados.Should().ContainSingle();
    }

    [Fact]
    public async Task Si_una_repeticion_simultanea_gana_el_guardado_devuelve_el_mensaje()
    {
        var c = Sembrar(Pasos.Derivada);
        c.Traspasar(_asesor);
        _repositorio.Choca = true;
        _repositorio.GanaElRepetido = true;
        var id = Guid.NewGuid();

        var resultado = await EscribirAsync(c.IdConversacion, _asesor, id);

        resultado.Valor.IdMensaje.Should().Be(id);
    }

    private Conversacion Sembrar(string paso, TipoCanal canal = TipoCanal.Whatsapp)
    {
        var c = Conversacion.Abrir(Guid.NewGuid(), canal, Convert.FromHexString(Datos.Huella), DateTimeOffset.UtcNow);
        c.RegistrarMensaje(Mensaje.Crear(Emisor.Prospecto, TipoMensaje.Texto, "hola", DateTimeOffset.UtcNow));
        c.GuardarAvance(paso);
        _repositorio.Agregar(c);
        return c;
    }

    private Task<Result<Dtos.V1.ConversacionDto>> AceptarAsync(Guid conversacion, Guid asesor) =>
        new AceptarDerivacionManejador(_repositorio, _publicador).HandleAsync(new(conversacion, asesor), Cancelacion);

    private Task<Result<Dtos.V1.MensajeDto>> EscribirAsync(Guid conversacion, Guid asesor, Guid? idMensaje = null) =>
        new EnviarMensajeAsesorManejador(_repositorio, Salida).HandleAsync(
            new(conversacion, asesor, idMensaje ?? Guid.NewGuid(), "Buenos días"),
            Cancelacion
        );
}
