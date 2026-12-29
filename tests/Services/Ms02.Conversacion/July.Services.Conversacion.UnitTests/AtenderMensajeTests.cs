using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AprobarCambio.V1;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Features.ProponerCambio.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>CU-08 flujo 1: un caso por paso y por alternativo de la máquina de estados.</summary>
public sealed partial class AtenderMensajeTests
{
    private const string Necesidad = "Quiero un préstamo secreto para mi tienda";

    private readonly Escenario _e = new();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    private Conversacion Conversacion => _e.Conversaciones.Conversaciones.Single();

    private EnviarMensaje Ultimo => _e.Publicador.Enviados.Last();

    [Theory]
    [InlineData(TipoCanal.Whatsapp)]
    [InlineData(TipoCanal.Web)]
    public async Task El_primer_mensaje_abre_la_conversacion_y_muestra_bienvenida_y_aviso(TipoCanal canal)
    {
        var entrada = Datos.Recibido("hola", canal, codigo: "VERANO", etiqueta: "verano-2026");

        (await _e.AtenderAsync(entrada)).Should().BeTrue();

        Conversacion.UltimoPaso.Should().Be(Pasos.Aviso);
        Conversacion.Estado.Should().Be(EstadoConversacion.Activa);
        Conversacion.VersionAviso.Should().Be(Datos.VersionAviso);
        Conversacion.CampanaCodigo.Should().Be("VERANO");
        Conversacion.Historial.Select(m => m.Emisor).Should().Equal(Emisor.Prospecto, Emisor.July);
        _e.Publicador.Eventos.OfType<ConversacionIniciada>().Should().ContainSingle().Which.Canal.Should().Be(canal);
        _e.Publicador.Avisos.Should()
            .ContainSingle(a => a.RolDestino == RolColaborador.Marketing)
            .Which.Contenido.Should()
            .Contain("campaña VERANO")
            .And.NotContain(Datos.Telefono)
            .And.NotContain("hola");
        Ultimo.Contenido.Should().Contain(Datos.Bienvenida).And.Contain(Datos.Aviso);
        Ultimo.Opciones.Should().Equal("Acepto", "No acepto");
        Ultimo.TelefonoCifrado.Should().Be(entrada.TelefonoCifrado);
        Ultimo.HuellaSesion.Should().Be(entrada.HuellaSesion);
        _e.Comprension.Textos.Should().BeEmpty();
        _e.Prospectos.Creados.Single().Telefono.Should().Be(canal == TipoCanal.Web ? null : Datos.Telefono);
    }

    [Theory]
    [InlineData(null, null, "origen directo")]
    [InlineData("0991112233", null, "campaña no reconocida")]
    public async Task El_aviso_a_marketing_no_repite_una_etiqueta_no_reconocida(
        string? etiqueta,
        string? codigo,
        string esperado
    )
    {
        await _e.AtenderAsync(Datos.Recibido("hola", etiqueta: etiqueta, codigo: codigo));

        _e.Publicador.Avisos.Single().Contenido.Should().Contain(esperado).And.NotContain(Datos.Telefono);
    }

    [Fact]
    public async Task Un_mensaje_repetido_no_se_atiende_dos_veces()
    {
        var entrada = Datos.Recibido("hola");
        await _e.AtenderAsync(entrada);
        var eventos = _e.Publicador.Eventos.Count;

        (await _e.AtenderAsync(entrada)).Should().BeFalse();

        _e.Publicador.Eventos.Should().HaveCount(eventos);
        Conversacion.Historial.Should().HaveCount(2);
    }

    [Fact]
    public async Task El_mismo_telefono_o_la_misma_sesion_continuan_la_conversacion()
    {
        await _e.AtenderAsync(Datos.Recibido("hola"));
        await _e.AtenderAsync(Datos.Recibido("otra vez"));
        await _e.AtenderAsync(Datos.Recibido("hola", TipoCanal.Web));
        await _e.AtenderAsync(Datos.Recibido("sigo", TipoCanal.Web));

        _e.Conversaciones.Conversaciones.Should().HaveCount(2);
        _e.Publicador.Eventos.OfType<ConversacionIniciada>().Should().HaveCount(2);
    }

    [Fact]
    public async Task Sin_aceptar_el_aviso_se_repite_y_el_texto_no_va_a_MS03()
    {
        await _e.AtenderAsync(Datos.Recibido("hola"));

        await _e.AtenderAsync(Datos.Recibido("mi cédula es 1103456789"));

        Conversacion.UltimoPaso.Should().Be(Pasos.Aviso);
        Ultimo.Opciones.Should().Equal("Acepto", "No acepto");
        _e.Comprension.Textos.Should().BeEmpty();
        _e.Prospectos.Consentimientos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Acepto", null)]
    [InlineData("Acepto ✔", "ACEPTO")]
    public async Task Aceptar_registra_el_consentimiento_con_la_version_vista_y_muestra_el_menu(
        string contenido,
        string? opcion
    )
    {
        await _e.AtenderAsync(Datos.Recibido("hola"));
        // Se publica otra versión mientras el prospecto lee: cuenta la que vio.
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.AvisoPrivacidad, "nuevo", "v2"));

        await _e.AtenderAsync(Datos.Recibido(contenido, opcion: opcion));

        _e.Prospectos.Consentimientos.Single().Should().Be((Conversacion.IdProspecto, true, Datos.VersionAviso));
        Conversacion.UltimoPaso.Should().Be(Pasos.Menu);
        Ultimo.Contenido.Should().Be(Datos.Menu);
        Ultimo.Opciones.Should().Equal("Solicitar un crédito", "Hablar con un asesor");
    }

    [Fact]
    public async Task Rechazar_deja_solo_informacion_general_sin_MS03()
    {
        _e.Plantillas.Plantillas.Add(
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "Abrimos de 8 a 17.", clave: "horario")
        );
        await _e.AtenderAsync(Datos.Recibido("hola"));
        await _e.AtenderAsync(Datos.Recibido("No acepto"));

        _e.Prospectos.Consentimientos.Single().Aceptado.Should().BeFalse();
        Conversacion.UltimoPaso.Should().Be(Pasos.MenuBasico);
        Ultimo.Opciones.Should().Equal("Horarios de atención", "Acepto");

        await _e.AtenderAsync(Datos.Recibido("¿Cuál es el horario?"));
        _e.Publicador.Enviados.Select(m => m.Contenido).Should().Contain("Abrimos de 8 a 17.");
        await _e.AtenderAsync(Datos.Recibido("quiero un crédito"));

        Ultimo.Contenido.Should().Be(Datos.MenuBasico);
        Conversacion.UltimoPaso.Should().Be(Pasos.MenuBasico);
        _e.Comprension.Textos.Should().BeEmpty();
    }

    [Fact]
    public async Task Desde_el_menu_basico_Acepto_registra_la_version_vigente_ya_vista()
    {
        await _e.LlegarAsync("No acepto");

        await _e.AtenderAsync(Datos.Recibido("Acepto"));

        _e.Prospectos.Consentimientos.Last().Should().Be((Conversacion.IdProspecto, true, Datos.VersionAviso));
        Conversacion.UltimoPaso.Should().Be(Pasos.Menu);
    }

    [Fact]
    public async Task Desde_el_menu_basico_Acepto_muestra_primero_un_aviso_nuevo()
    {
        await _e.LlegarAsync("No acepto");
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.AvisoPrivacidad, "Aviso nuevo.", "v2"));

        await _e.AtenderAsync(Datos.Recibido("Acepto"));

        _e.Prospectos.Consentimientos.Should().ContainSingle();
        Conversacion.UltimoPaso.Should().Be(Pasos.Aviso);
        Ultimo.Contenido.Should().Contain("Aviso nuevo.");
    }

    [Fact]
    public async Task Un_credito_con_linea_se_confirma_y_Si_registra_el_lead()
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");
        await _e.LlegarAsync("Acepto", Necesidad);

        Conversacion.UltimoPaso.Should().Be(Pasos.ConfirmarLinea);
        Ultimo.Contenido.Should().Contain("Microcrédito");
        Ultimo.Opciones.Should().Equal("Sí", "No");

        await _e.AtenderAsync(Datos.Recibido("si"));

        _e.Prospectos.ConsultasSocio.Should().ContainSingle();
        _e.Leads.Registrados.Single()
            .Should()
            .Be((Conversacion.IdProspecto, Conversacion.IdConversacion, "MICRO", Necesidad));
        Conversacion.UltimoPaso.Should().Be(Pasos.Registrado);
        Conversacion.NumeroSeguimiento.Should().Be(LeadsDoble.Numero);
        Ultimo.Contenido.Should().Contain(LeadsDoble.Numero);
    }

    [Fact]
    public async Task En_la_web_no_se_consulta_la_condicion_de_socio()
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");
        await _e.AtenderAsync(Datos.Recibido("hola", TipoCanal.Web));
        await _e.AtenderAsync(Datos.Recibido("Acepto", TipoCanal.Web));
        await _e.AtenderAsync(Datos.Recibido(Necesidad, TipoCanal.Web));

        await _e.AtenderAsync(Datos.Recibido("Sí", TipoCanal.Web));

        _e.Prospectos.ConsultasSocio.Should().BeEmpty();
        _e.Leads.Registrados.Should().ContainSingle();
    }

    [Fact]
    public async Task Si_la_consulta_de_socio_falla_el_lead_se_registra_igual()
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");
        _e.Prospectos.FallaSocio = new TimeoutException();
        await _e.LlegarAsync("Acepto", Necesidad, "Sí");

        _e.Leads.Registrados.Should().ContainSingle();
        Conversacion.UltimoPaso.Should().Be(Pasos.Registrado);
    }

    [Theory]
    [InlineData(Intencion.Desconocida, null)]
    [InlineData(Intencion.Credito, "NO_EXISTE")]
    public async Task Sin_linea_reconocida_se_ofrecen_las_vigentes(Intencion intencion, string? linea)
    {
        _e.Comprension.Respuesta = new(intencion, linea);

        await _e.LlegarAsync("Acepto", Necesidad);

        Conversacion.UltimoPaso.Should().Be(Pasos.ElegirLinea);
        Ultimo.Opciones.Should().Equal("Microcrédito", "Consumo");
    }

    [Fact]
    public async Task Con_MS03_caido_se_ofrecen_las_lineas()
    {
        _e.Comprension.Falla = new HttpRequestException("caído");

        await _e.LlegarAsync("Acepto", Necesidad);

        Conversacion.UltimoPaso.Should().Be(Pasos.ElegirLinea);
    }

    [Fact]
    public async Task Rechazar_la_linea_propuesta_ofrece_las_demas()
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");

        await _e.LlegarAsync("Acepto", Necesidad, "No");

        Conversacion.UltimoPaso.Should().Be(Pasos.ElegirLinea);
        _e.Leads.Registrados.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Consumo", "CONSUMO")]
    [InlineData("microcredito", "MICRO")]
    public async Task Elegir_una_linea_ofrecida_registra_el_lead_con_la_necesidad(string eleccion, string codigo)
    {
        await _e.LlegarAsync("Acepto", Necesidad, eleccion);

        _e.Leads.Registrados.Single().Linea.Should().Be(codigo);
        _e.Leads.Registrados.Single().Necesidad.Should().Be(Necesidad);
    }

    [Theory]
    [InlineData(Pasos.ConfirmarLinea)]
    [InlineData(Pasos.ElegirLinea)]
    public async Task Otra_respuesta_al_confirmar_o_elegir_se_trata_como_en_el_menu(string paso)
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, paso == Pasos.ConfirmarLinea ? "MICRO" : null);
        await _e.LlegarAsync("Acepto", Necesidad);
        Conversacion.UltimoPaso.Should().Be(paso);
        _e.Comprension.Respuesta = new(Intencion.HablarConAsesor, null);

        await _e.AtenderAsync(Datos.Recibido("mejor con una persona"));

        Conversacion.UltimoPaso.Should().Be(Pasos.Derivada);
    }

    [Theory]
    [InlineData("¿Cuál es el horario de atención?", "De 8 a 17.", Pasos.Menu)]
    [InlineData("¿Tienen parqueadero?", Datos.Menu, Pasos.Menu)]
    public async Task Una_pregunta_frecuente_se_responde_sin_salir_del_menu(string texto, string esperado, string paso)
    {
        _e.Plantillas.Plantillas.Add(
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "De 8 a 17.", clave: "horario atención")
        );
        _e.Comprension.Respuesta = new(Intencion.PreguntaFrecuente, null);

        await _e.LlegarAsync("Acepto", texto);

        Ultimo.Contenido.Should().Be(esperado);
        Conversacion.UltimoPaso.Should().Be(paso);
    }

    [Fact]
    public async Task Pedir_un_asesor_deriva_sin_el_contenido_y_no_repite_la_derivacion()
    {
        _e.Comprension.Respuesta = new(Intencion.HablarConAsesor, null);
        await _e.LlegarAsync("Acepto", "quiero hablar con una persona, mi clave es 1234");

        Conversacion.UltimoPaso.Should().Be(Pasos.Derivada);
        Conversacion.Estado.Should().Be(EstadoConversacion.Activa);
        _e.Publicador.Eventos.OfType<ConversacionDerivada>()
            .Should()
            .ContainSingle()
            .Which.IdConversacion.Should()
            .Be(Conversacion.IdConversacion);
        _e.Publicador.Avisos.Should()
            .ContainSingle(a => a.RolDestino == RolColaborador.Asesor)
            .Which.Contenido.Should()
            .NotContain("clave");
        Ultimo.Opciones.Should().Equal("Volver al menú");
        var enviados = _e.Publicador.Enviados.Count();

        await _e.AtenderAsync(Datos.Recibido("¿sigue ahí?"));

        _e.Publicador.Eventos.OfType<ConversacionDerivada>().Should().ContainSingle();
        _e.Publicador.Enviados.Should().HaveCount(enviados);
        Conversacion.Historial[^1].Contenido.Should().Be("¿sigue ahí?");
    }

    [Fact]
    public async Task Desde_la_derivacion_Volver_al_menu_lo_muestra()
    {
        _e.Comprension.Respuesta = new(Intencion.HablarConAsesor, null);
        await _e.LlegarAsync("Acepto", "un asesor", "Volver al menú");

        Conversacion.UltimoPaso.Should().Be(Pasos.Menu);
        Ultimo.Contenido.Should().Be(Datos.Menu);
    }

    [Fact]
    public async Task Con_el_lead_registrado_recuerda_el_numero_y_atiende_preguntas_y_asesor()
    {
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "De 8 a 17.", clave: "horario"));
        await _e.LlegarAsync("Acepto", Necesidad, "Consumo");

        await _e.AtenderAsync(Datos.Recibido("quiero otro"));
        Ultimo.Contenido.Should().Contain(LeadsDoble.Numero);
        _e.Comprension.Respuesta = new(Intencion.PreguntaFrecuente, null);
        await _e.AtenderAsync(Datos.Recibido("horario"));
        Ultimo.Contenido.Should().Be("De 8 a 17.");
        await _e.AtenderAsync(Datos.Recibido("¿algo más?"));
        Ultimo.Contenido.Should().Contain(LeadsDoble.Numero);
        _e.Leads.Registrados.Should().ContainSingle();
        _e.Comprension.Respuesta = new(Intencion.HablarConAsesor, null);
        await _e.AtenderAsync(Datos.Recibido("un asesor"));

        Conversacion.UltimoPaso.Should().Be(Pasos.Derivada);
    }

    [Theory]
    [InlineData(Pasos.Menu)]
    [InlineData(Pasos.ConfirmarLinea)]
    [InlineData(Pasos.ElegirLinea)]
    [InlineData(Pasos.Registrado)]
    [InlineData(Pasos.Derivada)]
    public async Task El_retiro_se_registra_desde_cualquier_paso_posterior_al_consentimiento(string paso)
    {
        await _e.LlegarAsync("Acepto");
        Conversacion.ProponerLinea("MICRO", Necesidad);
        Conversacion.GuardarAvance(paso);
        _e.Comprension.Respuesta = new(Intencion.RetirarConsentimiento, null);

        await _e.AtenderAsync(Datos.Recibido("retiro mi consentimiento"));

        _e.Prospectos.Consentimientos.Last().Should().Be((Conversacion.IdProspecto, false, Datos.VersionAviso));
        Conversacion.UltimoPaso.Should().Be(Pasos.Retirado);
        Ultimo.Contenido.Should().Be(Datos.MenuBasico);
        var llamadas = _e.Comprension.Textos.Count;
        await _e.AtenderAsync(Datos.Recibido("hola"));
        _e.Comprension.Textos.Should().HaveCount(llamadas);
    }

    [Theory]
    [InlineData(Pasos.Menu, false, true)]
    [InlineData(Pasos.Menu, false, false)]
    [InlineData(Pasos.ConfirmarLinea, false, true)]
    [InlineData(Pasos.ConfirmarLinea, false, false)]
    [InlineData(Pasos.ElegirLinea, false, true)]
    [InlineData(Pasos.ElegirLinea, false, false)]
    [InlineData(Pasos.Derivada, false, true)]
    [InlineData(Pasos.Derivada, false, false)]
    [InlineData(Pasos.Registrado, false, true)]
    [InlineData(Pasos.Registrado, false, false)]
    [InlineData(Pasos.Derivada, true, true)]
    [InlineData(Pasos.Derivada, true, false)]
    [InlineData(Pasos.Registrado, true, true)]
    [InlineData(Pasos.Registrado, true, false)]
    public async Task Sin_comprension_el_retiro_evidente_se_registra(string paso, bool derivada, bool caido)
    {
        await _e.LlegarAsync("Acepto");
        Conversacion.ProponerLinea("MICRO", Necesidad);
        Conversacion.GuardarAvance(paso);
        if (derivada)
        {
            Conversacion.Traspasar(Guid.NewGuid());
        }

        _e.Comprension.Falla = caido ? new HttpRequestException("caído") : null;

        await _e.AtenderAsync(Datos.Recibido("Quiero retirar mi consentimiento"));

        _e.Prospectos.Consentimientos.Last().Should().Be((Conversacion.IdProspecto, false, Datos.VersionAviso));
        Conversacion.UltimoPaso.Should().Be(Pasos.Retirado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task En_el_aviso_no_hay_consentimiento_que_retirar_y_se_repite(bool caido)
    {
        await _e.LlegarAsync();
        _e.Comprension.Falla = caido ? new HttpRequestException("caído") : null;

        await _e.AtenderAsync(Datos.Recibido("Quiero retirar mi consentimiento"));

        Conversacion.UltimoPaso.Should().Be(Pasos.Aviso);
        Ultimo.Opciones.Should().Equal("Acepto", "No acepto");
        _e.Prospectos.Consentimientos.Should().BeEmpty();
        _e.Comprension.Textos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Revoco la autorización", true)]
    [InlineData("RETIRO mi consentimiento", true)]
    [InlineData("ya no quiero seguir, retiro mi consentimiento", true)]
    [InlineData("no quiero retirar mi consentimiento", false)]
    [InlineData("no deseo revocar la autorización", false)]
    [InlineData("no retiro mi consentimiento", false)]
    [InlineData("quiero retirar mi dinero", false)]
    public async Task Sin_comprension_solo_cuenta_la_frase_que_pide_el_retiro(string texto, bool retira)
    {
        await _e.LlegarAsync("Acepto");

        await _e.AtenderAsync(Datos.Recibido(texto));

        (Conversacion.UltimoPaso == Pasos.Retirado).Should().Be(retira);
        _e.Prospectos.Consentimientos.Last().Aceptado.Should().Be(!retira);
    }

    [Fact]
    public async Task Otra_intencion_de_MS03_manda_sobre_la_mencion_del_retiro()
    {
        await _e.LlegarAsync("Acepto");
        _e.Comprension.Respuesta = new(Intencion.PreguntaFrecuente, null);

        await _e.AtenderAsync(Datos.Recibido("¿Cómo retiro mi consentimiento?"));

        Conversacion.UltimoPaso.Should().Be(Pasos.Menu);
        _e.Prospectos.Consentimientos.Should().ContainSingle();
    }

    [Fact]
    public async Task Derivada_guarda_el_mensaje_avisa_al_asesor_y_July_no_responde()
    {
        var asesor = Guid.NewGuid();
        await _e.LlegarAsync("Acepto");
        Conversacion.Traspasar(asesor);
        var enviados = _e.Publicador.Enviados.Count();

        await _e.AtenderAsync(Datos.Recibido("dato reservado"));
        await _e.AtenderAsync(Datos.Recibido(string.Empty, tipo: TipoMensaje.Audio));

        _e.Publicador.Enviados.Should().HaveCount(enviados);
        _e.Publicador.Avisos.Where(a => a.IdColaboradorDestino == asesor)
            .Should()
            .HaveCount(2)
            .And.OnlyContain(a => !a.Contenido.Contains("reservado"));
        Conversacion.Historial[^1].IdColaboradorDestino.Should().Be(asesor);
        _e.Comprension.Textos.Should().Equal("dato reservado");
    }

    [Fact]
    public async Task Derivada_tambien_admite_el_retiro()
    {
        await _e.LlegarAsync("Acepto");
        Conversacion.Traspasar(Guid.NewGuid());
        _e.Comprension.Respuesta = new(Intencion.RetirarConsentimiento, null);

        await _e.AtenderAsync(Datos.Recibido("retiro mi consentimiento"));
        await _e.AtenderAsync(Datos.Recibido("y ahora"));

        _e.Prospectos.Consentimientos.Last().Aceptado.Should().BeFalse();
        Conversacion.Estado.Should().Be(EstadoConversacion.Derivada);
        _e.Comprension.Textos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(TipoMensaje.Audio, Pasos.Aviso)]
    [InlineData(TipoMensaje.Imagen, Pasos.Menu)]
    [InlineData(TipoMensaje.Audio, Pasos.MenuBasico)]
    [InlineData(TipoMensaje.Audio, Pasos.ConfirmarLinea)]
    [InlineData(TipoMensaje.Audio, Pasos.ElegirLinea)]
    [InlineData(TipoMensaje.Imagen, Pasos.Derivada)]
    [InlineData(TipoMensaje.Imagen, Pasos.Registrado)]
    public async Task Audio_o_imagen_se_guardan_y_se_repite_el_paso(TipoMensaje tipo, string paso)
    {
        await _e.LlegarAsync("Acepto");
        Conversacion.ProponerLinea("MICRO", Necesidad);
        Conversacion.GuardarAvance(paso);
        var avisos = _e.Publicador.Avisos.Count();

        await _e.AtenderAsync(Datos.Recibido(string.Empty, tipo: tipo));

        Conversacion.UltimoPaso.Should().Be(paso);
        Conversacion.Historial.Last(m => m.Emisor == Emisor.Prospecto).Adjuntos.Should().ContainSingle();
        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Contain("solo puedo leer");
        _e.Publicador.Avisos.Should().HaveCount(avisos);
        _e.Comprension.Textos.Should().BeEmpty();
    }

    [Fact]
    public async Task Una_linea_propuesta_que_ya_no_existe_se_cambia_por_las_vigentes()
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");
        await _e.LlegarAsync("Acepto", Necesidad);
        _e.Catalogo.Lineas.Remove(Datos.Micro);

        await _e.AtenderAsync(Datos.Recibido(string.Empty, tipo: TipoMensaje.Audio));

        Conversacion.UltimoPaso.Should().Be(Pasos.ElegirLinea);
    }

    [Theory]
    // Ofrecer: sin línea detectada y con línea detectada.
    [InlineData(Pasos.Menu, Necesidad, null, Necesidad)]
    [InlineData(Pasos.Menu, Necesidad, "MICRO", Necesidad)]
    // Confirmar («No»), repetir (audio) y elegir: la necesidad anterior se conserva.
    [InlineData(Pasos.ConfirmarLinea, "No", null, "anterior")]
    [InlineData(Pasos.ConfirmarLinea, "otra", null, "anterior")]
    [InlineData(Pasos.ConfirmarLinea, "", null, "anterior")]
    [InlineData(Pasos.ElegirLinea, "Consumo", null, "anterior")]
    [InlineData(Pasos.ElegirLinea, "", null, "anterior")]
    public async Task Sin_catalogo_lo_dice_y_ofrece_el_menu_sin_perder_la_necesidad(
        string paso,
        string texto,
        string? detectada,
        string necesidad
    )
    {
        await _e.LlegarAsync("Acepto");
        if (paso != Pasos.Menu)
        {
            Conversacion.ProponerLinea("MICRO", "anterior");
            Conversacion.GuardarAvance(paso);
        }

        _e.Comprension.Respuesta = new(detectada is null ? Intencion.Desconocida : Intencion.Credito, detectada);
        foreach (var vacio in new[] { false, true })
        {
            _e.Catalogo.Falla = vacio ? null : new HttpRequestException(Necesidad);
            if (vacio)
            {
                _e.Catalogo.Lineas.Clear();
                Conversacion.GuardarAvance(paso);
            }

            await _e.AtenderAsync(
                Datos.Recibido(texto, tipo: texto.Length == 0 ? TipoMensaje.Audio : TipoMensaje.Texto)
            );

            Conversacion.UltimoPaso.Should().Be(Pasos.Menu);
            Conversacion.Necesidad.Should().Be(necesidad);
            _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Contain("no puedo mostrarte las líneas");
            Ultimo.Contenido.Should().Be(Datos.Menu);
            Ultimo.Opciones.Should().Contain("Hablar con un asesor");
        }

        _e.Registro.Mensajes.Should().NotContain(m => m.Contains("secreto"));
        _e.Leads.Registrados.Should().BeEmpty();
    }

    [Fact]
    public async Task Sin_catalogo_al_elegir_linea_todavia_se_atiende_el_retiro()
    {
        await _e.LlegarAsync("Acepto", Necesidad);
        _e.Catalogo.Falla = new HttpRequestException("caído");
        _e.Comprension.Respuesta = new(Intencion.RetirarConsentimiento, null);

        await _e.AtenderAsync(Datos.Recibido("retiro mi consentimiento"));

        Conversacion.UltimoPaso.Should().Be(Pasos.Retirado);
    }

    [Fact]
    public async Task Una_pregunta_frecuente_responde_el_valor_viejo_hasta_que_se_aprueba_el_nuevo()
    {
        _e.Plantillas.Plantillas.Add(
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "La tasa es {tasaConsumo} %.", clave: "tasa")
        );
        await _e.AprobarAsync(await _e.ProponerAsync("tasaConsumo", "16"));
        await _e.LlegarAsync("Acepto");
        _e.Comprension.Respuesta = new(Intencion.PreguntaFrecuente, null);

        var propuesta = await _e.ProponerAsync("tasaConsumo", "15.60");
        await _e.AtenderAsync(Datos.Recibido("¿Qué tasa tienen?"));
        var antes = Ultimo.Contenido;
        await _e.AprobarAsync(propuesta);
        await _e.AtenderAsync(Datos.Recibido("¿Qué tasa tienen?"));

        antes.Should().Be("La tasa es 16 %.");
        Ultimo.Contenido.Should().Be("La tasa es 15.60 %.");
    }

    [Fact]
    public async Task Una_pregunta_frecuente_con_una_variable_sin_valor_no_se_responde_y_se_registra()
    {
        _e.Plantillas.Plantillas.Add(
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "La tasa es {tasaConsumo} %.", clave: "tasa")
        );
        await _e.LlegarAsync("Acepto");
        _e.Comprension.Respuesta = new(Intencion.PreguntaFrecuente, null);
        await _e.ProponerAsync("tasaConsumo", "16");

        await _e.AtenderAsync(Datos.Recibido("¿Qué tasa tienen?"));

        Ultimo.Contenido.Should().Be(Datos.Menu);
        _e.Publicador.Enviados.Should().NotContain(m => m.Contenido.Contains('{'));
        _e.Registro.Mensajes.Should().Contain(m => m.Contains("tasaConsumo"));
    }

    [Theory]
    [InlineData(TipoPlantilla.Bienvenida)]
    [InlineData(TipoPlantilla.Menu)]
    [InlineData(TipoPlantilla.MenuBasico)]
    public async Task El_guion_y_los_menus_usan_el_valor_vigente_y_sin_el_no_se_envian(TipoPlantilla tipo)
    {
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(tipo, "Desde {tasaConsumo} %."));
        var rechazar = tipo == TipoPlantilla.MenuBasico ? "No acepto" : "Acepto";

        var sinValor = () => _e.LlegarAsync(rechazar);

        await sinValor.Should().ThrowAsync<InvalidOperationException>().WithMessage("*tasaConsumo*");
        _e.Publicador.Enviados.Should().NotContain(m => m.Contenido.Contains('{'));

        await _e.AprobarAsync(await _e.ProponerAsync("tasaConsumo", "16"));
        _e.Conversaciones.Conversaciones.Clear();
        await _e.LlegarAsync(rechazar);

        _e.Publicador.Enviados.Should().Contain(m => m.Contenido.Contains("Desde 16 %."));
    }

    [Fact]
    public async Task Sin_variables_no_se_consultan_los_parametros()
    {
        await _e.LlegarAsync("Acepto");

        _e.Parametros.Lecturas.Should().Be(0);
    }

    [Fact]
    public async Task Un_fallo_de_MS04_se_propaga_para_reintentar()
    {
        _e.Prospectos.Falla = new HttpRequestException("caído");

        var atender = () => _e.AtenderAsync(Datos.Recibido("hola"));

        await atender.Should().ThrowAsync<HttpRequestException>();
        _e.Conversaciones.Conversaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task Un_fallo_de_MS05_se_propaga_para_reintentar()
    {
        _e.Leads.Falla = new HttpRequestException("caído");

        var atender = () => _e.LlegarAsync("Acepto", Necesidad, "Consumo");

        await atender.Should().ThrowAsync<HttpRequestException>();
    }

    [Theory]
    [InlineData(TipoPlantilla.Bienvenida)]
    [InlineData(TipoPlantilla.AvisoPrivacidad)]
    public async Task Sin_una_plantilla_obligatoria_el_error_dice_cual_y_no_inventa_el_texto(TipoPlantilla tipo)
    {
        _e.Plantillas.Plantillas.RemoveAll(p => p.Tipo == tipo);

        var atender = () => _e.AtenderAsync(Datos.Recibido("hola"));

        (await atender.Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should()
            .Contain(ValorCls.De(tipo));
        _e.Publicador.Enviados.Should().BeEmpty();
    }

    [Fact]
    public async Task Los_registros_no_llevan_el_texto_ni_el_telefono()
    {
        _e.Comprension.Falla = new HttpRequestException(Necesidad);
        _e.Prospectos.FallaSocio = new HttpRequestException(Datos.Telefono);

        await _e.LlegarAsync("Acepto", Necesidad, "Consumo");

        _e.Registro.Mensajes.Should().HaveCount(2);
        _e.Registro.Mensajes.Should().NotContain(m => m.Contains("secreto") || m.Contains(Datos.Telefono));
    }

    private sealed class Escenario
    {
        public ConversacionesEnMemoria Conversaciones { get; } = new();

        public PlantillasEnMemoria Plantillas { get; } = new();

        public ParametrosEnMemoria Parametros { get; } = new();

        public ProspectosDoble Prospectos { get; } = new();

        public LeadsDoble Leads { get; } = new();

        public ComprensionDoble Comprension { get; } = new();

        public CatalogoDoble Catalogo { get; } = new();

        public PublicadorEnMemoria Publicador { get; } = new();

        private SolicitudesDoble? _solicitudes;

        public SolicitudesDoble Solicitudes => _solicitudes ??= new(Prospectos);

        public RegistroEnMemoria<AtenderMensajeManejador> Registro { get; } = new();

        public RelojDoble Reloj { get; } = new();

        public SimulacionesDoble Simulaciones { get; } = new();

        public PrecalificacionesDoble Precalificaciones { get; } = new();

        public AgendaDoble Agenda { get; } = new();

        public async Task<bool> AtenderAsync(MensajeRecibido mensaje)
        {
            var manejador = new AtenderMensajeManejador(
                Conversaciones,
                Plantillas,
                Parametros,
                Prospectos,
                Leads,
                Comprension,
                Catalogo,
                new Salida(Publicador, Prospectos, Datos.Cifrador, Reloj),
                Publicador,
                Datos.Cifrador,
                FlujoDos(),
                Cierre(),
                Registro
            );
            return (await manejador.HandleAsync(new(mensaje), Cancelacion)).Valor;
        }

        public async Task<Guid> ProponerAsync(string clave, string valor)
        {
            var manejador = new ProponerCambioManejador(Parametros, new PublicadorEnMemoria(), TimeProvider.System);
            var id = Guid.NewGuid();
            (await manejador.HandleAsync(new(new(id, clave, valor), Guid.NewGuid()), Cancelacion))
                .Exito.Should()
                .BeTrue();
            return id;
        }

        public async Task AprobarAsync(Guid id)
        {
            var manejador = new AprobarCambioManejador(Parametros, new PublicadorEnMemoria());
            (await manejador.HandleAsync(new(id, Guid.NewGuid()), Cancelacion)).Exito.Should().BeTrue();
        }

        /// <summary>Saludo y, después, cada texto en orden.</summary>
        public async Task LlegarAsync(params string[] textos)
        {
            await AtenderAsync(Datos.Recibido("hola"));
            foreach (var texto in textos)
            {
                await AtenderAsync(Datos.Recibido(texto));
            }
        }

        private FlujoDosCierre Cierre() =>
            new(
                Solicitudes,
                Simulaciones,
                Precalificaciones,
                Agenda,
                Prospectos,
                new FlujoDosSimulacion(Solicitudes, Simulaciones, Leads, Prospectos, Catalogo),
                Reloj,
                NullLogger<FlujoDosCierre>.Instance
            );

        private FlujoDos FlujoDos()
        {
            var simulacion = new FlujoDosSimulacion(Solicitudes, Simulaciones, Leads, Prospectos, Catalogo);
            var cierre = Cierre();
            return new FlujoDos(
                Solicitudes,
                Prospectos,
                Leads,
                Catalogo,
                simulacion,
                cierre,
                NullLogger<FlujoDos>.Instance
            );
        }
    }

    private sealed class RegistroEnMemoria<T> : ILogger<T>
    {
        public List<string> Mensajes { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Mensajes.Add(formatter(state, exception) + exception);
    }
}
