using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>B0 y CU-08 flujo 2, pasos 37 a 86 y A6 a A14.</summary>
public sealed partial class AtenderMensajeTests
{
    private const string HorarioDiez = "05/01/2027 10:00 · Matriz Loja";

    private static readonly string[] TrasSimular =
    [
        "Ver el costo total",
        "Comparar otro monto o plazo",
        "Seguir con esta simulación",
    ];

    private static readonly string[] TrasElegir = ["Precalificar", "Ver líneas de crédito", "Ver requisitos"];

    [Theory]
    [InlineData(Pasos.Menu)]
    [InlineData(Pasos.Registrado)]
    [InlineData(Pasos.Derivada)]
    public async Task B0_Iniciar_mi_solicitud_no_pasa_por_MS03(string paso)
    {
        await RegistradoAsync();
        Conversacion.GuardarAvance(paso);
        _e.Comprension.Respuesta = new(Intencion.RetirarConsentimiento, null);
        var aMs03 = _e.Comprension.Textos.Count;

        await DecirleAsync("Iniciar mi solicitud");

        Conversacion.UltimoPaso.Should().Be(Pasos.Condiciones);
        _e.Comprension.Textos.Should().HaveCount(aMs03);
    }

    [Theory]
    [InlineData(Pasos.Aviso)]
    [InlineData(Pasos.MenuBasico)]
    [InlineData(Pasos.Retirado)]
    public async Task B0_Sin_consentimiento_Iniciar_mi_solicitud_no_inicia(string paso)
    {
        await RegistradoAsync();
        Conversacion.GuardarAvance(paso);

        await DecirleAsync("Iniciar mi solicitud");

        _e.Solicitudes.Iniciadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Pasos.Menu)]
    [InlineData(Pasos.Registrado)]
    public async Task B0_Con_el_lead_registrado_lo_que_no_se_entiende_no_ofrece_las_lineas(string paso)
    {
        await RegistradoAsync();
        Conversacion.GuardarAvance(paso);

        await DecirleAsync("quiero otra cosa");

        Conversacion.UltimoPaso.Should().Be(paso);
        Ultimo.Opciones.Should().Contain("Iniciar mi solicitud").And.NotContain("Microcrédito");
        Conversacion.LineaPropuesta.Should().Be("CONSUMO");
    }

    [Fact]
    public async Task B0_Si_la_linea_no_esta_vigente_al_iniciar_ofrece_las_vigentes_e_inicia_con_la_elegida()
    {
        await RegistradoAsync();
        _e.Solicitudes.RechazoInicio = new("MS06.LINEA_NO_VIGENTE", "x");

        await DecirleAsync("Iniciar mi solicitud");

        Conversacion.UltimoPaso.Should().Be(Pasos.Lineas);
        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Contain("ya no está vigente");
        Ultimo.Opciones.Should().Equal("Microcrédito", "Consumo");
        _e.Leads.Capturas.Should().BeEmpty();

        await DecirleAsync("Microcrédito");

        _e.Leads.Lineas.Should().Equal("MICRO");
        Conversacion.LineaPropuesta.Should().Be("MICRO");
        _e.Solicitudes.Iniciadas.Single().Linea.Should().Be("MICRO");
        Conversacion.UltimoPaso.Should().Be(Pasos.Condiciones);
    }

    [Fact]
    public async Task Pasos_37_a_42_simula_con_la_solicitud_y_muestra_cuota_y_tabla()
    {
        await ConfirmadaAsync();

        await DecirleAsync("Simular mi crédito");

        var s = _e.Simulaciones.Guardadas.Single();
        (s.Monto, s.Plazo, s.Linea).Should().Be((5000, 24, "CONSUMO"));
        Conversacion.UltimoPaso.Should().Be(Pasos.Simulada);
        Ultimo.Contenido.Should().Contain("208.33 USD").And.Contain("\n24 | ").And.NotContain("faltan");
        Ultimo.Opciones.Should().Equal(TrasSimular);
    }

    [Fact]
    public async Task Una_tabla_larga_se_corta_y_dice_cuantas_cuotas_faltan()
    {
        await ConfirmadaAsync();
        _e.Solicitudes.Datos[CampoSolicitud.Plazo] = "240";

        await DecirleAsync("Simular mi crédito");

        Ultimo.Contenido.Length.Should().BeLessThanOrEqualTo(3500);
        var faltan = 240 - Ultimo.Contenido.Split('\n').Count(l => l.Length > 0 && char.IsAsciiDigit(l[0]));
        Ultimo.Contenido.Should().EndWith($"… y faltan {faltan} cuotas.");
    }

    [Fact]
    public async Task Pasos_43_a_52_costo_total_y_seguir_elige_la_ultima()
    {
        await SimuladaAsync();

        await DecirleAsync("Ver el costo total");

        Ultimo.Contenido.Should().Contain("Intereses: 100.00 USD").And.Contain("(por definir)").And.Contain("5100.00");
        Conversacion.UltimoPaso.Should().Be(Pasos.Simulada);

        await DecirleAsync("Seguir con esta simulación");

        _e.Solicitudes.Elegida.Should().Be(_e.Simulaciones.Guardadas.Single().IdSimulacion);
        Conversacion.UltimoPaso.Should().Be(Pasos.Elegida);
        Ultimo.Opciones.Should().Equal(TrasElegir);
    }

    [Theory]
    [InlineData("Opción A", 24)]
    [InlineData("Opción B", 36)]
    public async Task Pasos_45_a_51_compara_con_la_anterior_y_elige(string opcion, int plazo)
    {
        await SimuladaAsync();
        await DecirleAsync("Comparar otro monto o plazo");
        Conversacion.UltimoPaso.Should().Be(Pasos.OtroEscenario);
        await DecirleAsync("no sé");
        Ultimo.Contenido.Should().Contain("5000 a 24 meses");

        await CompararAsync(plazo: 36);

        Conversacion.UltimoPaso.Should().Be(Pasos.Comparacion);
        Ultimo.Contenido.Should().Contain("Opción A: 5000.00 USD a 24").And.Contain("Opción B: 5000.00 USD a 36");
        Ultimo.Opciones.Should().Equal("Opción A", "Opción B", "Comparar otro monto o plazo");

        await DecirleAsync(opcion);

        _e.Solicitudes.Elegida.Should().Be(_e.Simulaciones.Guardadas.Single(s => s.Plazo == plazo).IdSimulacion);
        Conversacion.UltimoPaso.Should().Be(Pasos.Elegida);
    }

    [Fact]
    public async Task El_mismo_mensaje_no_duplica_la_simulacion_y_otro_con_el_mismo_texto_si_es_otra()
    {
        await SimuladaAsync();
        await DecirleAsync("Comparar otro monto o plazo");
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, null, 36);
        var mensaje = Datos.Recibido("36 meses");
        await _e.AtenderAsync(mensaje);

        // Reintento con la conversación sin guardar y una lectura distinta de MS-03.
        Conversacion.GuardarAvance(Pasos.OtroEscenario);
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 9000, 12);
        await _e.AtenderAsync(mensaje with { IdExterno = "reintento" });

        _e.Simulaciones.Guardadas.Should().HaveCount(2);
        Ultimo.Contenido.Should().Contain("Opción B: 5000.00 USD a 36");

        await DecirleAsync("Comparar otro monto o plazo");
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, null, 36);
        await DecirleAsync("36 meses");

        _e.Simulaciones.Guardadas.Should().HaveCount(3);
    }

    [Theory]
    [InlineData("MS07.FUERA_DE_RANGO", Pasos.OtroEscenario)]
    [InlineData("MS07.LINEA_NO_VIGENTE", Pasos.Lineas)]
    public async Task A6_el_rechazo_de_MS07_se_explica_y_deja_salida(string codigo, string paso)
    {
        await ConfirmadaAsync();
        _e.Simulaciones.Rechazo = new(codigo, "motivo de MS-07");

        await DecirleAsync("Simular mi crédito");

        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Be("motivo de MS-07");
        Conversacion.UltimoPaso.Should().Be(paso);
        Ultimo.Opciones.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Pasos_53_a_62_cambia_de_linea_con_tasa_y_plazos_y_simula_con_ella()
    {
        await ElegidaAsync();

        await DecirleAsync("Ver requisitos");
        Ultimo.Contenido.Should().Contain("- Planilla de luz");
        _e.Catalogo.CondicionesPedidas.Should().Equal(CondicionSocio.Socio);
        Ultimo.Opciones.Should().Equal(TrasElegir);

        await DecirleAsync("Ver líneas de crédito");
        Conversacion.UltimoPaso.Should().Be(Pasos.Lineas);
        await DecirleAsync("Consumo");
        // La misma, con la simulación ya elegida.
        Conversacion.UltimoPaso.Should().Be(Pasos.Elegida);
        _e.Leads.Lineas.Should().BeEmpty();

        await DecirleAsync("Ver líneas de crédito");
        await DecirleAsync("Microcrédito");

        _e.Leads.Lineas.Should().Equal("MICRO");
        (_e.Solicitudes.Linea, Conversacion.LineaPropuesta).Should().Be(("MICRO", "MICRO"));
        Conversacion.UltimoPaso.Should().Be(Pasos.LineaCambiada);
        Ultimo.Contenido.Should().Contain("16 % anual").And.Contain("12, 24 meses");
        Ultimo.Opciones.Should().Equal("Simular con esta línea", "Ver requisitos", "Ver líneas de crédito");

        await DecirleAsync("Simular con esta línea");

        _e.Simulaciones.Guardadas.Last().Linea.Should().Be("MICRO");
        Conversacion.UltimoPaso.Should().Be(Pasos.Simulada);

        // La de la línea anterior no se compara.
        await DecirleAsync("Comparar otro monto o plazo");
        await CompararAsync(plazo: 12);
        Ultimo.Contenido.Should().Contain("Opción A: 5000.00 USD a 24").And.Contain("Opción B: 5000.00 USD a 12");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A8_una_linea_que_salio_de_vigencia_ofrece_las_vigentes(bool enLead)
    {
        await ElegidaAsync();
        await DecirleAsync("Ver líneas de crédito");
        var rechazo = new Rechazo(enLead ? "MS05.LINEA_NO_VIGENTE" : "MS06.LINEA_NO_VIGENTE", "no vigente");
        _e.Leads.RechazoLinea = enLead ? rechazo : null;
        _e.Solicitudes.RechazoCambio = enLead ? null : rechazo;

        await DecirleAsync("Microcrédito");

        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Be("no vigente");
        Conversacion.UltimoPaso.Should().Be(Pasos.Lineas);
        Conversacion.LineaPropuesta.Should().Be("CONSUMO");
    }

    [Theory]
    [InlineData(ResultadoPrecalificacion.Apto, null)]
    [InlineData(ResultadoPrecalificacion.ARevisar, "REV-1")]
    public async Task Pasos_63_a_72_y_A11_comunica_el_resultado_preliminar(
        ResultadoPrecalificacion resultado,
        string? caso
    )
    {
        await ElegidaAsync();
        _e.Prospectos.FallaSocio = new HttpRequestException("core caído");
        _e.Precalificaciones.Respuesta = new(resultado, 500, "Explicación de MS-09.", caso);

        await DecirleAsync("Precalificar");

        _e.Prospectos.ConsultasSocio.Should().NotBeEmpty();
        Conversacion.UltimoPaso.Should().Be(Pasos.Resultado);
        Ultimo.Contenido.Should().Contain("preliminar y no vinculante").And.Contain("Explicación de MS-09.");
        Ultimo.Contenido.Should().NotContainEquivalentOf("aprobado");
        Ultimo.Contenido.Contains("REV-1", StringComparison.Ordinal).Should().Be(caso is not null);
        Ultimo.Opciones.Should().Equal("Ver documentos", "Agendar una cita");
    }

    [Theory]
    [InlineData("MS09.SIN_REGLA", Pasos.Elegida, "Hablar con un asesor")]
    [InlineData("MS09.SIN_SIMULACION", Pasos.LineaCambiada, "Simular con esta línea")]
    [InlineData("MS09.SIMULACION_NO_VALIDA", Pasos.LineaCambiada, "Simular con esta línea")]
    public async Task Un_rechazo_de_MS09_se_explica_y_deja_salida(string codigo, string paso, string salida)
    {
        await ElegidaAsync();
        _e.Precalificaciones.Rechazo = new(codigo, "motivo.");

        await DecirleAsync("Precalificar");

        Conversacion.UltimoPaso.Should().Be(paso);
        Ultimo.Opciones.Should().Contain(salida);
    }

    [Fact]
    public async Task A12_no_apto_ofrece_la_alternativa_y_elegirla_vuelve_a_2_52()
    {
        await NoAptoAsync();

        Conversacion.UltimoPaso.Should().Be(Pasos.NoApto);
        Ultimo.Contenido.Should().Contain("3000.00 USD a 24 meses");
        Ultimo.Opciones.Should().Equal("Elegir esta alternativa", "Simular otra vez", "Hablar con un asesor");
        await DecirleAsync("mmm");
        Ultimo.Opciones.Should().Equal("Elegir esta alternativa", "Simular otra vez", "Hablar con un asesor");

        await DecirleAsync("Elegir esta alternativa");

        _e.Solicitudes.Elegida.Should().Be(_e.Simulaciones.Guardadas.Single(s => s.Origen == "SUGERIDA").IdSimulacion);
        Conversacion.UltimoPaso.Should().Be(Pasos.Elegida);
    }

    [Fact]
    public async Task A12_una_alternativa_rechazada_no_entra_en_la_comparacion_siguiente()
    {
        await NoAptoAsync();

        await DecirleAsync("Simular otra vez");
        await CompararAsync(plazo: 36);

        Ultimo.Contenido.Should().Contain("Opción A: 5000.00 USD a 24").And.NotContain("3000.00");
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(900, true)]
    public async Task A12_sin_alternativa_o_fuera_de_edad_no_ofrece_elegirla(int capacidad, bool edad)
    {
        await ElegidaAsync();
        _e.Simulaciones.Alternativa = edad ? (3000, 24) : null;
        _e.Precalificaciones.Respuesta = new(ResultadoPrecalificacion.NoApto, capacidad, "Motivo.");

        await DecirleAsync("Precalificar");

        Ultimo.Opciones.Should().Equal("Simular otra vez", "Hablar con un asesor");
        _e.Simulaciones.Guardadas.Should().ContainSingle();
    }

    [Fact]
    public async Task Pasos_73_a_86_documentos_agencia_horario_cita_y_recordatorio()
    {
        await ResultadoAsync();

        await DecirleAsync("Ver documentos");
        Conversacion.UltimoPaso.Should().Be(Pasos.Documentos);
        Ultimo.Opciones.Should().Equal("Agendar una cita");
        await DecirleAsync("Agendar una cita");
        Conversacion.UltimoPaso.Should().Be(Pasos.Agencias);
        Ultimo.Opciones.Should().Equal("Matriz Loja", "Catamayo");

        await DecirleAsync("Matriz Loja");

        Conversacion.AgenciaPropuesta.Should().Be("LOJA");
        Ultimo.Contenido.Should().Contain("hora de Ecuador");
        Ultimo.Opciones.Should().Equal(HorarioDiez, "05/01/2027 11:00 · Matriz Loja", "Otra agencia");

        await DecirleAsync(HorarioDiez);

        var (lead, cita) = _e.Agenda.Citas.Values.Single();
        (lead, cita).Should().Be((LeadsDoble.IdLead, new CitaRespuesta("LOJA", AgendaDoble.Diez)));
        Conversacion.UltimoPaso.Should().Be(Pasos.CitaReservada);
        Ultimo.Contenido.Should().Contain("05/01/2027 10:00").And.Contain("Matriz Loja");

        await DecirleAsync("gracias");
        Ultimo.Contenido.Should().Contain("Tu cita: 05/01/2027 10:00");
        _e.Agenda.Citas.Should().ContainSingle();

        // Volver del menú no ofrece reservar otra.
        Conversacion.GuardarAvance(Pasos.Menu);
        await DecirleAsync("Iniciar mi solicitud");
        Conversacion.UltimoPaso.Should().Be(Pasos.CitaReservada);
    }

    [Fact]
    public async Task El_reintento_de_la_reserva_no_duplica_aunque_el_horario_ya_no_este_libre()
    {
        await HorariosAsync();
        var mensaje = Datos.Recibido(HorarioDiez);
        await _e.AtenderAsync(mensaje);

        Conversacion.GuardarAvance(Pasos.Horarios);
        await _e.AtenderAsync(mensaje with { IdExterno = "reintento" });

        _e.Agenda.Citas.Should().ContainSingle();
        Conversacion.UltimoPaso.Should().Be(Pasos.CitaReservada);
    }

    [Fact]
    public async Task Un_horario_ocupado_vuelve_a_ofrecer_los_libres_y_sin_ninguno_otra_agencia()
    {
        await HorariosAsync();
        _e.Agenda.Libres["LOJA"].Remove(AgendaDoble.Diez);

        await DecirleAsync(HorarioDiez);

        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Contain("ya está reservado");
        Ultimo.Opciones.Should().Equal("05/01/2027 11:00 · Matriz Loja", "Otra agencia");

        _e.Agenda.Libres["LOJA"].Clear();
        await DecirleAsync("05/01/2027 11:00 · Matriz Loja");

        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Be("No hay horarios libres en Matriz Loja.");
        Conversacion.UltimoPaso.Should().Be(Pasos.Agencias);
        Ultimo.Opciones.Should().Equal("Catamayo");
        _e.Agenda.Citas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("05/01/2027 10:00 · Catamayo")]
    [InlineData("Agendar una cita")]
    public async Task Una_opcion_tardia_repite_los_horarios_sin_reservar(string tardia)
    {
        await HorariosAsync();

        await DecirleAsync(tardia);

        _e.Agenda.Citas.Should().BeEmpty();
        Conversacion.UltimoPaso.Should().Be(Pasos.Horarios);
        Ultimo.Opciones.Should().Contain(HorarioDiez);
    }

    [Theory]
    [InlineData(Pasos.Simulada)]
    [InlineData(Pasos.OtroEscenario)]
    [InlineData(Pasos.Comparacion)]
    [InlineData(Pasos.Elegida)]
    [InlineData(Pasos.Lineas)]
    [InlineData(Pasos.LineaCambiada)]
    [InlineData(Pasos.Resultado)]
    [InlineData(Pasos.NoApto)]
    [InlineData(Pasos.Documentos)]
    [InlineData(Pasos.Agencias)]
    [InlineData(Pasos.Horarios)]
    [InlineData(Pasos.CitaReservada)]
    public async Task Los_pasos_nuevos_repiten_la_pregunta_y_atienden_asesor_y_retiro(string paso)
    {
        await ElegidaAsync();
        Conversacion.ProponerAgencia("LOJA");
        Conversacion.GuardarAvance(paso);

        await _e.AtenderAsync(Datos.Recibido(string.Empty, tipo: TipoMensaje.Audio));
        Ultimo.Contenido.Should().NotContain("solo puedo leer");
        await DecirleAsync("Opción C");
        Ultimo.Contenido.Should().NotBeEmpty();
        var enCurso = Conversacion.UltimoPaso;

        await DecirleAsync("Quiero hablar con un asesor");
        Conversacion.UltimoPaso.Should().Be(Pasos.Derivada);
        Conversacion.GuardarAvance(enCurso);
        await DecirleAsync("Quiero retirar mi consentimiento");

        Conversacion.UltimoPaso.Should().Be(Pasos.Retirado);
    }

    private async Task ConfirmadaAsync()
    {
        await ResumenAsync();
        await DecirleAsync("Todo está correcto");
    }

    private async Task SimuladaAsync()
    {
        await ConfirmadaAsync();
        await DecirleAsync("Simular mi crédito");
    }

    private async Task ElegidaAsync()
    {
        await SimuladaAsync();
        await DecirleAsync("Seguir con esta simulación");
    }

    private async Task CompararAsync(int plazo)
    {
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, null, plazo);
        await DecirleAsync($"a {plazo} meses");
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null);
    }

    private async Task NoAptoAsync()
    {
        await ElegidaAsync();
        _e.Precalificaciones.Respuesta = new(ResultadoPrecalificacion.NoApto, 100, "Motivo.");
        await DecirleAsync("Precalificar");
    }

    private async Task ResultadoAsync()
    {
        await ElegidaAsync();
        await DecirleAsync("Precalificar");
    }

    private async Task HorariosAsync()
    {
        await ResultadoAsync();
        await DecirleAsync("Agendar una cita");
        await DecirleAsync("Matriz Loja");
    }
}
