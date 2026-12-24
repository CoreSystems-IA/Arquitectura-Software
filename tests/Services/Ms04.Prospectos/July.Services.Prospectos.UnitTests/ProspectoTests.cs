using July.Services.Prospectos.Models;
using July.Services.Prospectos.TestShared;
using July.Services.Prospectos.ValueObjects;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Prospectos.UnitTests;

public class ProspectoTests
{
    [Fact]
    public void Paso_5_el_prospecto_de_WhatsApp_nace_por_verificar_con_el_telefono_del_canal()
    {
        var telefono = Datos.Telefono();

        var prospecto = Datos.Whatsapp(telefono);

        prospecto.Canal.Should().Be(TipoCanal.Whatsapp);
        prospecto.Telefono.Should().Be(telefono);
        prospecto.TelefonoOrigen.Should().Be(OrigenDato.Declarado);
        prospecto.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);
        prospecto.ConsentimientoAceptado.Should().BeFalse();
        prospecto.CreadoEn.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Crear_rechaza_un_id_vacio_o_un_telefono_que_no_corresponde_al_canal()
    {
        FluentActions.Invoking(() => Prospecto.Crear(Guid.Empty, TipoCanal.Web)).Should().Throw<ArgumentException>();
        FluentActions
            .Invoking(() => Prospecto.Crear(Guid.NewGuid(), TipoCanal.Whatsapp))
            .Should()
            .Throw<ArgumentException>();
        FluentActions
            .Invoking(() => Prospecto.Crear(Guid.NewGuid(), TipoCanal.Whatsapp, "123"))
            .Should()
            .Throw<ArgumentException>();
        FluentActions
            .Invoking(() => Prospecto.Crear(Guid.NewGuid(), TipoCanal.Web, Datos.Telefono()))
            .Should()
            .Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Paso_20_y_20e_guardan_respuesta_version_y_fecha(bool aceptado)
    {
        var prospecto = Datos.Web();

        prospecto.RegistrarConsentimiento(aceptado, Datos.Version);

        prospecto.ConsentimientoAceptado.Should().Be(aceptado);
        prospecto.VersionAviso.Should().Be(Datos.Version);
        prospecto.FechaConsentimiento.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Repetir_la_respuesta_no_cambia_la_fecha_y_otra_version_si()
    {
        var prospecto = Datos.ConConsentimiento();
        var fecha = prospecto.FechaConsentimiento;

        prospecto.RegistrarConsentimiento(true, Datos.Version);
        prospecto.FechaConsentimiento.Should().Be(fecha);

        Thread.Sleep(2);
        prospecto.RegistrarConsentimiento(true, "v2");
        prospecto.FechaConsentimiento.Should().BeAfter(fecha!.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("123456789012345678901")]
    public void El_consentimiento_exige_una_version_de_hasta_20_caracteres(string version)
    {
        var registrar = () => Datos.Web().RegistrarConsentimiento(true, version);

        registrar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Sin_consentimiento_no_se_registra_identidad_ni_datos_del_core()
    {
        var retirado = Datos.ConConsentimiento();
        retirado.RegistrarConsentimiento(false, Datos.Version);
        foreach (var prospecto in new[] { Datos.Web(), retirado })
        {
            prospecto
                .Invoking(p => p.RegistrarIdentidad("Ana", null, null, null))
                .Should()
                .Throw<InvalidOperationException>();
            prospecto
                .Invoking(p => p.CompletarDesdeCore(CondicionSocio.NoSocio))
                .Should()
                .Throw<InvalidOperationException>();
            prospecto.Nombres.Should().BeNull();
        }
    }

    [Fact]
    public void Paso_16_registra_la_identidad_declarada()
    {
        var (cedula, correo, telefono) = (Datos.Cedula(), Datos.Correo(), Datos.Telefono());
        var prospecto = Datos.ConConsentimiento();

        prospecto.RegistrarIdentidad("Ana Prueba", cedula, correo, telefono);

        prospecto.Nombres.Should().Be("Ana Prueba");
        prospecto.Cedula.Should().Be(cedula);
        prospecto.Correo.Should().Be(correo);
        prospecto.Telefono.Should().Be(telefono);
        new[] { prospecto.NombresOrigen, prospecto.CedulaOrigen, prospecto.CorreoOrigen, prospecto.TelefonoOrigen }
            .Should()
            .AllBeEquivalentTo(OrigenDato.Declarado);
    }

    [Fact]
    public void Repetir_un_dato_del_core_conserva_su_origen_y_los_nulos_no_borran()
    {
        var prospecto = Datos.ConConsentimiento();
        prospecto.CompletarDesdeCore(CondicionSocio.Socio, nombres: "Ana Core");

        prospecto.RegistrarIdentidad("Ana Core", null, null, null);
        prospecto.RegistrarIdentidad(null, null, Datos.Correo(), null);

        prospecto.Nombres.Should().Be("Ana Core");
        prospecto.NombresOrigen.Should().Be(OrigenDato.Core);
    }

    [Fact]
    public void Con_otra_cedula_se_descarta_lo_que_dijo_el_core()
    {
        var prospecto = Datos.ConConsentimiento();
        prospecto.RegistrarIdentidad(null, Datos.Cedula(), null, null);
        prospecto.CompletarDesdeCore(
            CondicionSocio.Socio,
            new DateOnly(2020, 1, 1),
            edad: 30,
            actividadRegistrada: "Comercio"
        );

        prospecto.RegistrarIdentidad(null, Datos.Cedula(), null, null);

        prospecto.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);
        prospecto.FechaIngresoSocio.Should().BeNull();
        prospecto.Edad.Should().BeNull();
        prospecto.ActividadRegistrada.Should().BeNull();
        prospecto.SocioConsultadoEn.Should().BeNull();
    }

    [Fact]
    public void Identidad_no_valida_se_rechaza_sin_cambiar_nada()
    {
        var prospecto = Datos.ConConsentimiento();
        (string?, string?, string?, string?)[] casos =
        [
            (" ", null, null, null),
            (new string('a', 151), null, null, null),
            ("Ana", "123", null, null),
            ("Ana", null, "sin-arroba", null),
            ("Ana", null, null, "123"),
        ];

        foreach (var (nombres, cedula, correo, telefono) in casos)
        {
            prospecto
                .Invoking(p => p.RegistrarIdentidad(nombres, cedula, correo, telefono))
                .Should()
                .Throw<ArgumentException>();
        }

        prospecto.Nombres.Should().BeNull();
    }

    [Fact]
    public void En_WhatsApp_el_telefono_es_el_del_canal()
    {
        var telefono = Datos.Telefono();
        var prospecto = Datos.ConConsentimiento(Datos.Whatsapp(telefono));

        prospecto.RegistrarIdentidad(null, null, null, telefono);

        prospecto
            .Invoking(p => p.RegistrarIdentidad(null, null, null, Datos.Telefono()))
            .Should()
            .Throw<InvalidOperationException>();
        prospecto.Telefono.Should().Be(telefono);
    }

    [Fact]
    public void Paso_31_completa_desde_el_core()
    {
        var cedula = Datos.Cedula();
        var prospecto = Datos.ConConsentimiento();

        prospecto.CompletarDesdeCore(
            CondicionSocio.Socio,
            new DateOnly(2019, 5, 2),
            "Ana Core",
            cedula,
            Datos.Correo(),
            120,
            "Comercio"
        );

        prospecto.CondicionSocio.Should().Be(CondicionSocio.Socio);
        prospecto.FechaIngresoSocio.Should().Be(new DateOnly(2019, 5, 2));
        prospecto.Cedula.Should().Be(cedula);
        prospecto.CedulaOrigen.Should().Be(OrigenDato.Core);
        prospecto.CorreoOrigen.Should().Be(OrigenDato.Core);
        prospecto.Edad.Should().Be(120);
        prospecto.SocioConsultadoEn.Should().NotBeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(121)]
    public void La_edad_va_de_0_a_120(int edad)
    {
        var completar = () => Datos.ConConsentimiento().CompletarDesdeCore(CondicionSocio.Socio, edad: edad);

        completar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Solo_un_socio_tiene_fecha_de_ingreso()
    {
        var prospecto = Datos.ConConsentimiento();

        prospecto
            .Invoking(p => p.CompletarDesdeCore(CondicionSocio.NoSocio, new DateOnly(2020, 1, 1)))
            .Should()
            .Throw<ArgumentException>();
        prospecto.SocioConsultadoEn.Should().BeNull();
    }

    [Fact]
    public void La_cedula_exige_provincia_tercer_digito_y_verificador()
    {
        var valida = Datos.Cedula();
        var otroVerificador = valida[..9] + (char)('0' + ((valida[9] - '0' + 1) % 10));

        Formatos.EsCedula(valida).Should().BeTrue();
        Formatos.EsCedula(ConVerificador("30" + valida[2..9])).Should().BeTrue();
        Formatos.EsCedula(otroVerificador).Should().BeFalse();
        Formatos.EsCedula(ConVerificador("00" + valida[2..9])).Should().BeFalse();
        Formatos.EsCedula(ConVerificador("25" + valida[2..9])).Should().BeFalse();
        Formatos.EsCedula(ConVerificador("016" + valida[3..9])).Should().BeFalse();
        Formatos.EsCedula(valida[..9]).Should().BeFalse();
        Formatos.EsCedula(valida[..9] + "a").Should().BeFalse();
        Formatos.EsCedula(null).Should().BeFalse();
    }

    [Theory]
    [InlineData("a@b.ec", true)]
    [InlineData("a@b", false)]
    [InlineData("a b@c.ec", false)]
    [InlineData("a@b.ec\n", false)]
    [InlineData(null, false)]
    public void El_correo_tiene_usuario_y_dominio(string? correo, bool valido) =>
        Formatos.EsCorreo(correo).Should().Be(valido);

    [Fact]
    public void El_telefono_es_09_y_ocho_digitos()
    {
        var telefono = Datos.Telefono();

        Formatos.EsTelefono(telefono).Should().BeTrue();
        Formatos.EsTelefono(telefono[..9]).Should().BeFalse();
        Formatos.EsTelefono("+593" + telefono[1..]).Should().BeFalse();
        Formatos.EsTelefono(telefono + "\n").Should().BeFalse();
    }

    private static string ConVerificador(string nueve)
    {
        var suma = nueve.Select((c, i) => (c - '0') * (i % 2 == 0 ? 2 : 1)).Sum(p => p > 9 ? p - 9 : p);
        return nueve + (char)('0' + ((10 - (suma % 10)) % 10));
    }
}
