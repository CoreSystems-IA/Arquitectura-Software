using July.Services.Prospectos.Features.CrearProspecto.V1;
using July.Services.Prospectos.Features.RegistrarConsentimiento.V1;
using July.Services.Prospectos.Features.RegistrarIdentidad.V1;
using July.Services.Prospectos.Shared.Clients;
using July.Services.Prospectos.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;

namespace July.Services.Prospectos.UnitTests;

public class ValidadoresYCoreTests
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public void El_validador_de_alta_exige_id_canal_y_telefono_segun_el_canal()
    {
        var validador = new CrearProspectoValidador();
        var id = Guid.NewGuid();

        validador.Validate(new CrearProspectoComando(id, TipoCanal.Web)).IsValid.Should().BeTrue();
        validador
            .Validate(new CrearProspectoComando(id, TipoCanal.Whatsapp, Datos.Telefono()))
            .IsValid.Should()
            .BeTrue();
        CrearProspectoComando[] malos =
        [
            new(Guid.Empty, TipoCanal.Web),
            new(id, null),
            new(id, TipoCanal.Whatsapp),
            new(id, TipoCanal.Whatsapp, "123"),
            new(id, TipoCanal.Web, Datos.Telefono()),
        ];
        malos.Should().AllSatisfy(c => validador.Validate(c).IsValid.Should().BeFalse());
    }

    [Fact]
    public void El_validador_de_consentimiento_exige_respuesta_y_version()
    {
        var validador = new ConsentimientoValidador();

        validador.Validate(new ConsentimientoPeticion(false, Datos.Version)).IsValid.Should().BeTrue();
        ConsentimientoPeticion[] malos =
        [
            new(null, Datos.Version),
            new(true, null),
            new(true, " "),
            new(true, new string('v', 21)),
        ];
        malos.Should().AllSatisfy(c => validador.Validate(c).IsValid.Should().BeFalse());
    }

    [Fact]
    public void El_validador_de_identidad_exige_un_dato_y_su_formato()
    {
        var validador = new IdentidadValidador();

        validador
            .Validate(new IdentidadPeticion("Ana", Datos.Cedula(), Datos.Correo(), Datos.Telefono()))
            .IsValid.Should()
            .BeTrue();
        validador.Validate(new IdentidadPeticion(Correo: Datos.Correo())).IsValid.Should().BeTrue();
        IdentidadPeticion[] malos =
        [
            new(),
            new(Nombres: " "),
            new(Nombres: new string('a', 151)),
            new(Cedula: "123"),
            new(Correo: "sin-arroba"),
            new(Telefono: "123"),
        ];
        malos.Should().AllSatisfy(c => validador.Validate(c).IsValid.Should().BeFalse());
    }

    [Fact]
    public async Task El_core_simulado_valida_la_cedula_contra_su_lista()
    {
        var mala = Datos.Cedula();
        var core = Core(new() { CedulasNoValidas = [mala] });

        (await core.ValidarCedulaAsync(mala, Cancelacion)).Should().BeFalse();
        (await core.ValidarCedulaAsync(Datos.Cedula(), Cancelacion)).Should().BeTrue();
    }

    [Fact]
    public async Task El_core_simulado_completa_al_socio_por_cedula_o_por_telefono()
    {
        var (cedula, telefono) = (Datos.Cedula(), Datos.Telefono());
        var core = Core(
            new()
            {
                Socios =
                [
                    new()
                    {
                        Cedula = cedula,
                        Telefono = telefono,
                        Nombres = "Ana Socia",
                        FechaIngreso = new DateOnly(2015, 6, 1),
                        Edad = 41,
                        Actividad = "Agricultura",
                    },
                ],
            }
        );
        var porTelefono = Datos.ConConsentimiento(Datos.Whatsapp(telefono));
        var porCedula = Datos.ConConsentimiento();
        porCedula.RegistrarIdentidad(null, cedula, null, null);

        foreach (var prospecto in new[] { porTelefono, porCedula })
        {
            (await core.ConsultarSocioAsync(prospecto, Cancelacion)).Should().Be(CondicionSocio.Socio);
            prospecto.Nombres.Should().Be("Ana Socia");
            prospecto.Cedula.Should().Be(cedula);
            prospecto.FechaIngresoSocio.Should().Be(new DateOnly(2015, 6, 1));
            prospecto.Edad.Should().Be(41);
            prospecto.ActividadRegistrada.Should().Be("Agricultura");
        }

        // Con una cédula distinta, el teléfono de un socio no trae sus datos.
        var ajeno = Datos.ConConsentimiento(Datos.Whatsapp(telefono));
        ajeno.RegistrarIdentidad(null, Datos.Cedula(), null, null);
        (await core.ConsultarSocioAsync(ajeno, Cancelacion)).Should().Be(CondicionSocio.NoSocio);
        ajeno.Nombres.Should().BeNull();
    }

    [Fact]
    public async Task El_core_simulado_rechaza_todo_en_produccion()
    {
        var core = Core(new(), Environments.Production);
        var prospecto = Datos.ConConsentimiento(Datos.Whatsapp(Datos.Telefono()));

        await core.Invoking(c => c.ValidarCedulaAsync(Datos.Cedula(), Cancelacion))
            .Should()
            .ThrowAsync<InvalidOperationException>();
        await core.Invoking(c => c.ConsultarSocioAsync(prospecto, Cancelacion))
            .Should()
            .ThrowAsync<InvalidOperationException>();
    }

    private static SistemaCoreSimulado Core(DatosSistemaCoreSimulado datos, string entorno = "Development") =>
        new(Options.Create(datos), new HostingEnvironment { EnvironmentName = entorno });
}
