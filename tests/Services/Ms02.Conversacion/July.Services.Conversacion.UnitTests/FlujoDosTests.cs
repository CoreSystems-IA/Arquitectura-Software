using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Configuration;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>CU-08 flujo 2, pasos 1 a 36 y A1 a A4.</summary>
public sealed partial class AtenderMensajeTests
{
    private const string Cedula = "1710034065";
    private const string OtroTelefono = "0987654321";

    private static readonly string[] Correcciones =
    [
        "Monto",
        "Plazo",
        "Destino",
        "Nombres",
        "Cédula",
        "Correo",
        "Teléfono",
        "Ingresos",
        "Actividad",
    ];

    [Fact]
    public async Task Paso_1_Iniciar_mi_solicitud_abre_la_solicitud_y_pide_el_monto()
    {
        await RegistradoAsync();
        Ultimo.Opciones.Should().Equal("Iniciar mi solicitud", "Hablar con un asesor");

        await DecirleAsync("Iniciar mi solicitud");

        var (solicitud, lead, prospecto, linea) = _e.Solicitudes.Iniciadas.Single();
        solicitud.Should().NotBeEmpty();
        (lead, prospecto, linea).Should().Be((LeadsDoble.IdLead, Conversacion.IdProspecto, "CONSUMO"));
        _e.Leads.Capturas.Should().Equal(LeadsDoble.IdLead);
        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir).Should().Be((Pasos.Condiciones, CampoSolicitud.Monto));
        Ultimo.Contenido.Should().Contain("¿Cuánto necesitas?").And.Contain("de 500 a 20000");
    }

    [Fact]
    public async Task Paso_1_con_intencion_CREDITO_tambien_inicia()
    {
        await RegistradoAsync();
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");

        await DecirleAsync("sí, quiero avanzar con el crédito");

        Conversacion.UltimoPaso.Should().Be(Pasos.Condiciones);
        // La línea sigue siendo la del lead.
        _e.Solicitudes.Iniciadas.Single().Linea.Should().Be("CONSUMO");
    }

    [Fact]
    public async Task Del_monto_a_la_confirmacion_un_dato_por_mensaje_sin_datos_sensibles_en_MS03_ni_en_claro()
    {
        await CapturaAsync();
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 5000, 24, "mercadería");
        await DecirleAsync("5000 a 24 meses para mercadería");
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null);
        Conversacion.UltimoPaso.Should().Be(Pasos.Identidad);
        Ultimo.Contenido.Should().Contain("nombres");
        var aMs03 = _e.Comprension.Textos.Count;

        await DecirleAsync("Ana Prueba");
        await DecirleAsync("17100 34065");
        await DecirleAsync("ana@prueba.ec");
        await DecirleAsync("098-765-4321");
        Conversacion.UltimoPaso.Should().Be(Pasos.Ingresos);
        await DecirleAsync("1400");
        await DecirleAsync("asesor de ventas");

        Conversacion.UltimoPaso.Should().Be(Pasos.Resumen);
        Ultimo.Opciones.Should().Equal("Todo está correcto", "Corregir un dato");
        Ultimo.Contenido.Should().Contain("••••••4065").And.Contain("••••••4321");
        // A MS-04 llegan sin enmascarar.
        _e.Prospectos.Identidad[CampoSolicitud.Cedula].Should().Be(Cedula);
        _e.Prospectos.Identidad[CampoSolicitud.Telefono].Should().Be(OtroTelefono);
        _e.Comprension.Textos.Should().HaveCount(aMs03);

        await DecirleAsync("Todo está correcto");

        _e.Solicitudes.Confirmaciones.Should().Be(1);
        Conversacion.UltimoPaso.Should().Be(Pasos.Confirmada);
        Ultimo.Opciones.Should().Equal("Simular mi crédito");
        _e.Comprension.Textos.Should().HaveCount(aMs03);
        Conversacion.Historial.Select(m => m.Contenido).Should().Contain("••••••4065").And.Contain("••••••4321");
        Conversacion
            .Historial.Select(m => m.Contenido)
            .Concat(_e.Publicador.Enviados.Select(m => m.Contenido))
            .Should()
            .NotContain(t => t!.Contains("34065") || t.Contains("654321"));
        _e.Registro.Mensajes.Should().BeEmpty();

        // Lo que no se entiende repite el paso.
        await DecirleAsync("ya está");
        Conversacion.UltimoPaso.Should().Be(Pasos.Confirmada);
        Ultimo.Opciones.Should().Equal("Simular mi crédito");
    }

    [Fact]
    public async Task Paso_8_lo_que_MS03_no_trae_va_tal_cual_y_el_error_se_explica()
    {
        await CapturaAsync();

        await DecirleAsync("unos cinco mil");

        _e.Solicitudes.Registrados.Should().Equal(new DatoSolicitud(CampoSolicitud.Monto, "unos cinco mil"));
        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Contain("en números");
        Conversacion.CampoPorCorregir.Should().Be(CampoSolicitud.Monto);

        await DecirleAsync("5000");

        Ultimo.Contenido.Should().Contain("plazo");
        Ultimo.Opciones.Should().Equal("12 meses", "24 meses");

        // Un número suelto al pedir el plazo no pisa el monto.
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 24);
        await DecirleAsync("24");

        _e.Solicitudes.Datos[CampoSolicitud.Monto].Should().Be("5000");
        _e.Solicitudes.Datos[CampoSolicitud.Plazo].Should().Be("24");
        Conversacion.CampoPorCorregir.Should().Be(CampoSolicitud.Destino);
    }

    [Fact]
    public async Task Sin_MS08_el_monto_se_pregunta_sin_limites()
    {
        await RegistradoAsync();
        _e.Catalogo.Falla = new HttpRequestException("caído");

        await DecirleAsync("Iniciar mi solicitud");

        Ultimo.Contenido.Should().StartWith("¿Cuánto necesitas?\n");
    }

    [Theory]
    [InlineData(CampoSolicitud.Cedula, "MS04.VALIDACION", "La cédula tiene 10 dígitos.")]
    [InlineData(CampoSolicitud.Correo, "MS04.VALIDACION", "Ese correo no parece válido")]
    [InlineData(CampoSolicitud.Nombres, "MS04.VALIDACION", "nombres y apellidos, hasta 150")]
    [InlineData(CampoSolicitud.Telefono, "MS04.VALIDACION", "empiece con 09")]
    [InlineData(CampoSolicitud.Cedula, "MS04.CEDULA_NO_VALIDA", "texto de MS-04")]
    [InlineData(CampoSolicitud.Telefono, "MS04.TELEFONO_DEL_CANAL", "texto de MS-04")]
    [InlineData(CampoSolicitud.Cedula, "MS04.CORE_NO_DISPONIBLE", "en unos minutos")]
    public async Task A2_y_A3_un_dato_rechazado_por_MS04_se_explica_y_se_sigue_en_el(
        CampoSolicitud campo,
        string codigo,
        string esperado
    )
    {
        await EnPasoAsync(Pasos.Identidad, campo);
        _e.Prospectos.Rechazo = new(codigo, "texto de MS-04");

        await DecirleAsync("x");

        _e.Publicador.Enviados.Select(m => m.Contenido).Should().Contain(t => t.Contains(esperado));
        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir).Should().Be((Pasos.Identidad, campo));
    }

    [Theory]
    [InlineData("Sí, son correctos")]
    [InlineData("si")]
    public async Task A1_un_socio_por_WhatsApp_confirma_sus_datos_enmascarados(string respuesta)
    {
        await SocioAsync();

        Conversacion.UltimoPaso.Should().Be(Pasos.DatosSocio);
        Ultimo.Contenido.Should().Contain("Ana Prueba").And.Contain("••••••4065").And.NotContain(Cedula);
        Ultimo.Opciones.Should().Equal("Sí, son correctos", "Corregir un dato");
        await DecirleAsync("no sé");
        Ultimo.Opciones.Should().Equal("Sí, son correctos", "Corregir un dato");

        await DecirleAsync(respuesta);

        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir)
            .Should()
            .Be((Pasos.Ingresos, CampoSolicitud.IngresosMensuales));
    }

    [Fact]
    public async Task A1_el_socio_corrige_un_dato_y_sigue_la_captura()
    {
        await SocioAsync();

        await DecirleAsync("Corregir un dato");
        Ultimo.Opciones.Should().Equal("Nombres", "Cédula", "Correo", "Teléfono");
        await DecirleAsync("Correo");
        Ultimo.Contenido.Should().Contain("correo");
        await DecirleAsync("otra@prueba.ec");

        _e.Prospectos.Identidad[CampoSolicitud.Correo].Should().Be("otra@prueba.ec");
        Conversacion.UltimoPaso.Should().Be(Pasos.Ingresos);
    }

    [Fact]
    public async Task A1_en_la_web_no_se_muestran_datos_del_socio()
    {
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");
        foreach (var texto in new[] { "hola", "Acepto", "un crédito", "Sí", "Iniciar mi solicitud" })
        {
            await _e.AtenderAsync(Datos.Recibido(texto, TipoCanal.Web));
        }

        SembrarSocio();
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 5000, 24, "mercadería");
        await _e.AtenderAsync(Datos.Recibido("5000 a 24 meses para mercadería", TipoCanal.Web));

        Conversacion.UltimoPaso.Should().Be(Pasos.Ingresos);
    }

    [Theory]
    [InlineData("Monto", CampoSolicitud.Monto, "7000")]
    [InlineData("Destino", CampoSolicitud.Destino, "arreglar el local")]
    [InlineData("actividad", CampoSolicitud.ActividadEconomica, "tienda")]
    [InlineData("Cédula", CampoSolicitud.Cedula, "1710034065")]
    public async Task A4_corrige_un_dato_del_resumen_y_vuelve_al_resumen(
        string opcion,
        CampoSolicitud campo,
        string valor
    )
    {
        await ResumenAsync();
        var aMs03 = _e.Comprension.Textos.Count;

        await DecirleAsync("Corregir un dato");
        Ultimo.Opciones.Should().Equal(Correcciones);
        await DecirleAsync("otra cosa");
        Ultimo.Opciones.Should().Equal(Correcciones);
        await DecirleAsync(opcion);
        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir).Should().Be((Pasos.Correccion, campo));
        await DecirleAsync(valor);

        _e.Solicitudes.Datos.Concat(_e.Prospectos.Identidad)
            .Should()
            .Contain(new KeyValuePair<CampoSolicitud, string>(campo, valor));
        Conversacion.UltimoPaso.Should().Be(Pasos.Resumen);
        _e.Comprension.Textos.Should().HaveCount(aMs03);
    }

    [Theory]
    [InlineData("Monto", "cinco mil", "en números")]
    [InlineData("Correo", "x", "Ese correo")]
    public async Task A4_un_valor_no_valido_se_explica_y_se_pide_otra_vez(string opcion, string valor, string motivo)
    {
        await ResumenAsync();
        await DecirleAsync("Corregir un dato");
        await DecirleAsync(opcion);
        _e.Prospectos.Rechazo = opcion == "Correo" ? new("MS04.VALIDACION", "x") : null;

        await DecirleAsync(valor);

        Conversacion.UltimoPaso.Should().Be(Pasos.Correccion);
        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Contain(motivo);
        Ultimo.Contenido.Should().StartWith("Escribe el nuevo valor de:");
    }

    [Theory]
    [InlineData(Pasos.Condiciones, CampoSolicitud.Monto, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Identidad, CampoSolicitud.Cedula, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Ingresos, CampoSolicitud.ActividadEconomica, "Revoco la autorización", Pasos.Retirado)]
    [InlineData(Pasos.DatosSocio, null, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Resumen, null, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Correccion, null, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Correccion, CampoSolicitud.Nombres, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Confirmada, null, "Quiero retirar mi consentimiento", Pasos.Retirado)]
    [InlineData(Pasos.Condiciones, CampoSolicitud.Monto, "Hablar con un asesor", Pasos.Derivada)]
    [InlineData(Pasos.Identidad, CampoSolicitud.Nombres, "comuníqueme con una persona", Pasos.Derivada)]
    [InlineData(Pasos.Ingresos, CampoSolicitud.ActividadEconomica, "quiero hablar con un asesor", Pasos.Derivada)]
    [InlineData(Pasos.DatosSocio, null, "pásame con un humano", Pasos.Derivada)]
    [InlineData(Pasos.Resumen, null, "Hablar con un asesor", Pasos.Derivada)]
    [InlineData(Pasos.Correccion, CampoSolicitud.Cedula, "Hablar con un asesor", Pasos.Derivada)]
    [InlineData(Pasos.Confirmada, null, "Hablar con un asesor", Pasos.Derivada)]
    public async Task El_retiro_y_el_asesor_se_atienden_en_cada_paso_del_flujo_2(
        string paso,
        CampoSolicitud? campo,
        string texto,
        string esperado
    )
    {
        await EnPasoAsync(paso, campo);
        var aMs03 = _e.Comprension.Textos.Count;

        await DecirleAsync(texto);

        Conversacion.UltimoPaso.Should().Be(esperado);
        _e.Solicitudes.Registrados.Should().BeEmpty();
        _e.Prospectos.Identidad.Should().BeEmpty();
        // «Hablar con un asesor» estaba entre las opciones ofrecidas: no pasa por MS-03.
        var libre = paso is Pasos.Condiciones or Pasos.Confirmada && texto != "Hablar con un asesor";
        _e.Comprension.Textos.Should().HaveCount(aMs03 + (libre ? 1 : 0));
    }

    [Fact]
    public async Task Una_pregunta_frecuente_exige_el_signo_y_repite_la_pregunta_del_paso()
    {
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "De 8 a 17.", clave: "horario"));
        await EnPasoAsync(Pasos.Identidad, CampoSolicitud.Nombres);

        await DecirleAsync("¿Cuál es el horario?");

        _e.Publicador.Enviados.TakeLast(2).First().Contenido.Should().Be("De 8 a 17.");
        Ultimo.Contenido.Should().Contain("nombres");
        _e.Prospectos.Identidad.Should().BeEmpty();

        await DecirleAsync("Horario Pérez");

        _e.Prospectos.Identidad[CampoSolicitud.Nombres].Should().Be("Horario Pérez");
    }

    [Theory]
    [InlineData(Pasos.Condiciones, CampoSolicitud.Destino, "¿Para qué usarás")]
    [InlineData(Pasos.Identidad, CampoSolicitud.Correo, "correo electrónico")]
    [InlineData(Pasos.Ingresos, CampoSolicitud.IngresosMensuales, "¿Cuánto ganas")]
    [InlineData(Pasos.Correccion, CampoSolicitud.Telefono, "teléfono")]
    [InlineData(Pasos.Confirmada, null, "quedó confirmada")]
    public async Task Un_audio_repite_la_pregunta_del_paso(string paso, CampoSolicitud? campo, string esperado)
    {
        await EnPasoAsync(paso, campo);

        await _e.AtenderAsync(Datos.Recibido(string.Empty, tipo: TipoMensaje.Audio));

        Conversacion.UltimoPaso.Should().Be(paso);
        Ultimo.Contenido.Should().Contain(esperado);
    }

    [Theory]
    [InlineData("Ana Prueba", Pasos.Identidad)]
    [InlineData(null, Pasos.Condiciones)]
    public async Task Volver_del_asesor_por_el_menu_retoma_donde_estaba(string? nombres, string paso)
    {
        await CapturaAsync();
        if (nombres is not null)
        {
            _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 5000, 24, "mercadería");
            await DecirleAsync("5000 a 24 meses para mercadería");
            _e.Comprension.Respuesta = new(Intencion.Desconocida, null);
        }

        var campo = Conversacion.CampoPorCorregir;
        await DecirleAsync("Hablar con un asesor");
        await DecirleAsync("Volver al menú");
        Ultimo.Opciones.Should().EndWith("Iniciar mi solicitud");

        await DecirleAsync("Iniciar mi solicitud");

        (Conversacion.UltimoPaso, Conversacion.CampoPorCorregir).Should().Be((paso, campo));
        _e.Solicitudes.Iniciadas.Select(i => i.Solicitud).Distinct().Should().ContainSingle();
    }

    [Theory]
    [InlineData(EstadoSolicitud.EnCaptura, Pasos.Resumen)]
    [InlineData(EstadoSolicitud.Confirmada, Pasos.Confirmada)]
    public async Task Retomar_una_solicitud_completa_muestra_el_resumen_o_la_confirmacion(
        EstadoSolicitud estado,
        string paso
    )
    {
        await ResumenAsync();
        _e.Solicitudes.Estado = estado;
        Conversacion.GuardarAvance(Pasos.Menu);
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO");

        await DecirleAsync("quiero mi crédito");

        Conversacion.UltimoPaso.Should().Be(paso);
    }

    [Theory]
    [InlineData(Pasos.Condiciones, CampoSolicitud.Destino, "pagar a 1710034065", "pagar a ••••••4065")]
    [InlineData(Pasos.Correccion, CampoSolicitud.Destino, "avisar a ana@prueba.ec", "avisar a a***@prueba.ec")]
    [InlineData(Pasos.Ingresos, CampoSolicitud.ActividadEconomica, "tienda 098 765-4321", "tienda ••••••4321")]
    [InlineData(Pasos.Correccion, CampoSolicitud.ActividadEconomica, "RUC 1710034065001", "RUC ••••••5001")]
    [InlineData(Pasos.Ingresos, CampoSolicitud.IngresosMensuales, "12345678901", "12345678901")]
    public async Task El_texto_libre_llega_a_MS06_enmascarado_y_las_cifras_tal_cual(
        string paso,
        CampoSolicitud campo,
        string texto,
        string esperado
    )
    {
        await EnPasoAsync(paso, campo);

        await DecirleAsync(texto);

        _e.Solicitudes.Registrados.Should().Equal(new DatoSolicitud(campo, esperado));
    }

    [Fact]
    public async Task El_destino_que_trae_MS03_tambien_llega_enmascarado()
    {
        await EnPasoAsync(Pasos.Condiciones, CampoSolicitud.Monto);
        _e.Comprension.Respuesta = new(Intencion.Credito, "MICRO", 5000, 24, "pagar a 1710034065");

        await DecirleAsync("5000 a 24 meses para pagar");

        _e.Solicitudes.Datos[CampoSolicitud.Destino].Should().Be("pagar a ••••••4065");
    }

    [Theory]
    [InlineData("mi cédula es 1710034065.", "mi cédula es ••••••4065.")]
    [InlineData("llámame al 098 765-4321", "llámame al ••••••4321")]
    [InlineData("+593987654321", "+••••••4321")]
    [InlineData("5000 a 24 meses, 123456789", "5000 a 24 meses, 123456789")]
    [InlineData("Correo: ana.prueba@ejemplo.test.", "Correo: a***@ejemplo.test.")]
    public void Las_cedulas_y_telefonos_se_enmascaran(string texto, string esperado) =>
        Mensaje.Enmascarar(texto).Should().Be(esperado);

    [Fact]
    public void Lo_que_MS01_cifro_se_revela_al_entrar_y_un_cifrado_roto_falla()
    {
        var cifrador = new CifradorColumna(
            new ProveedorLlavesConfiguracion(
                new ConfigurationBuilder()
                    .AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Cifrado:Llaves:1"] = Convert.ToBase64String(new byte[32]),
                            ["Cifrado:LlaveIndice"] = Convert.ToBase64String(new byte[32]),
                        }
                    )
                    .Build()
            )
        );
        string Marcar(string base64) => $"{MensajeRecibido.InicioCifrado}{base64}{MensajeRecibido.FinCifrado}";
        var cifrado = Marcar(Convert.ToBase64String(cifrador.Cifrar("1710034065")));

        DatosCifrados
            .Revelar(Datos.Recibido($"cédula {cifrado}."), cifrador)
            .Contenido.Should()
            .Be("cédula 1710034065.");
        DatosCifrados.Revelar(Datos.Recibido("Hola"), cifrador).Contenido.Should().Be("Hola");
        var roto = () => DatosCifrados.Revelar(Datos.Recibido(Marcar("AAAA")), cifrador);
        roto.Should().Throw<System.Security.Cryptography.CryptographicException>();
    }

    private Task<bool> DecirleAsync(string texto) => _e.AtenderAsync(Datos.Recibido(texto));

    private async Task RegistradoAsync()
    {
        await _e.LlegarAsync("Acepto", Necesidad, "Consumo");
    }

    private async Task CapturaAsync()
    {
        await RegistradoAsync();
        await DecirleAsync("Iniciar mi solicitud");
    }

    /// <summary>Con la solicitud iniciada, July espera en ese paso.</summary>
    private async Task EnPasoAsync(string paso, CampoSolicitud? campo)
    {
        await RegistradoAsync();
        if (campo is { } c)
        {
            Conversacion.Esperar(paso, c);
        }
        else
        {
            Conversacion.GuardarAvance(paso);
        }
    }

    private void SembrarSocio()
    {
        _e.Prospectos.Condicion = CondicionSocio.Socio;
        _e.Prospectos.Identidad[CampoSolicitud.Nombres] = "Ana Prueba";
        _e.Prospectos.Identidad[CampoSolicitud.Cedula] = Cedula;
        _e.Prospectos.Identidad[CampoSolicitud.Correo] = "ana@prueba.ec";
        _e.Prospectos.Identidad[CampoSolicitud.Telefono] = OtroTelefono;
    }

    private async Task SocioAsync()
    {
        await CapturaAsync();
        SembrarSocio();
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null, 5000, 24, "mercadería");
        await DecirleAsync("5000 a 24 meses para mercadería");
        _e.Comprension.Respuesta = new(Intencion.Desconocida, null);
    }

    private async Task ResumenAsync()
    {
        await SocioAsync();
        await DecirleAsync("Sí, son correctos");
        await DecirleAsync("1400");
        await DecirleAsync("tienda de abarrotes");
        Conversacion.UltimoPaso.Should().Be(Pasos.Resumen);
    }
}
