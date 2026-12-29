using July.Services.Asignacion.Models;
using July.Services.Asignacion.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.UnitTests;

public sealed class AsignacionTests
{
    private static readonly DateTimeOffset Ahora = Datos.Ahora;
    private static readonly TimeSpan Espera = TimeSpan.FromHours(24);
    private static readonly Guid A = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = new("00000000-0000-0000-0000-00000000000b");

    [Fact]
    public void Espera_la_cita_hasta_su_limite_y_la_cita_la_adelanta()
    {
        var sola = Activa();
        var conCita = Activa();
        var citaAntes = Models.Asignacion.Nueva(Guid.NewGuid(), Ahora);
        citaAntes.RegistrarCita(Datos.Agencia, Ahora, Ahora);
        citaAntes.Pendiente(Ahora.AddDays(9)).Should().BeFalse("aún no la activó MS-11");
        Activar(citaAntes);

        conCita.RegistrarCita(Datos.Agencia, Ahora, Ahora.AddHours(1));

        sola.Pendiente(Ahora.Add(Espera).AddTicks(-1)).Should().BeFalse();
        sola.Pendiente(Ahora.Add(Espera)).Should().BeTrue();
        conCita.Pendiente(Ahora.AddHours(1)).Should().BeTrue();
        citaAntes.Pendiente(Ahora).Should().BeTrue();
    }

    [Fact]
    public void Una_cita_vieja_no_pisa_a_la_reprogramada()
    {
        var asignacion = Activa();

        asignacion.RegistrarCita(Datos.OtraAgencia, Ahora, Ahora);
        asignacion.RegistrarCita(Datos.Agencia, Ahora.AddMinutes(-1), Ahora);

        asignacion.Agencia.Should().Be(Datos.OtraAgencia);
    }

    [Fact]
    public void Un_LeadSincronizado_posterior_no_reasigna_y_un_estado_final_cierra()
    {
        var asignacion = Activa();
        var regla = Datos.Regla();
        asignacion.Asignar(regla, A, Ahora);

        Activar(asignacion);
        (asignacion.Estado, asignacion.IdAsesor).Should().Be((EstadoAsignacion.Asignado, (Guid?)A));
        Activar(asignacion, EstadoLead.Perdido);
        asignacion.Cerrar();

        (asignacion.Estado, asignacion.ProximoIntentoEn).Should().Be((EstadoAsignacion.Cerrado, (DateTimeOffset?)null));
        asignacion.Invoking(a => a.Asignar(regla, B, Ahora)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Elige_con_cupo_por_agencia_luego_carga_y_desempata_siempre_igual()
    {
        var asignacion = Activa();
        asignacion.RegistrarCita(Datos.Agencia, Ahora, Ahora);
        var regla = Datos.Regla(carga: "3");

        asignacion.Elegir(regla, [new(B, Datos.OtraAgencia, 0), new(A, Datos.Agencia, 2)]).Should().Be(A);
        asignacion.Elegir(regla, [new(B, Datos.Agencia, 0), new(A, Datos.Agencia, 2)]).Should().Be(B);
        asignacion.Elegir(regla, [new(B, Datos.Agencia, 1), new(A, Datos.Agencia, 1)]).Should().Be(A);
        asignacion.Elegir(regla, [new(A, Datos.Agencia, 1), new(B, Datos.Agencia, 1)]).Should().Be(A);
        asignacion.Elegir(regla, [new(A, Datos.Agencia, 3)]).Should().BeNull();
        asignacion.Elegir(regla, []).Should().BeNull();
    }

    [Fact]
    public void Sin_asesor_avisa_una_vez_y_no_vuelve_al_anterior()
    {
        var asignacion = Activa();
        var regla = Datos.Regla();
        asignacion.Asignar(regla, A, Ahora);

        asignacion.QuedarSinAsesor(Ahora).Should().BeTrue();
        asignacion.QuedarSinAsesor(Ahora).Should().BeFalse();

        (asignacion.IdAsesor, asignacion.IdAsesorAnterior).Should().Be(((Guid?)null, (Guid?)A));
        asignacion.Elegir(regla, [new(A, Datos.Agencia, 0)]).Should().BeNull();
        asignacion.Pendiente(Ahora).Should().BeFalse();
        asignacion.Pendiente(Ahora + Models.Asignacion.Reintento).Should().BeTrue();
    }

    [Fact]
    public void Se_acepta_solo_antes_de_vencer()
    {
        var justo = Activa();
        var tarde = Activa();
        var regla = Datos.Regla(plazo: "60");
        justo.Asignar(regla, A, Ahora);
        tarde.Asignar(regla, A, Ahora);
        var vence = Ahora.AddHours(1);

        tarde.Vencida(vence).Should().BeTrue();
        tarde.Aceptar(vence).Should().BeFalse();
        justo.Vencida(vence.AddTicks(-1)).Should().BeFalse();
        justo.Aceptar(vence.AddTicks(-1)).Should().BeTrue();
        justo.Aceptar(Ahora).Should().BeFalse();
        justo.Vencida(vence.AddDays(1)).Should().BeFalse();
        justo.ProximoIntentoEn.Should().BeNull();
    }

    [Theory]
    [InlineData("1", "1", true)]
    [InlineData("100", "10080", true)]
    [InlineData("0", "60", false)]
    [InlineData("101", "60", false)]
    [InlineData("5", "0", false)]
    [InlineData("5", "10081", false)]
    [InlineData("-1", "60", false)]
    [InlineData("cinco", "60", false)]
    public void La_regla_de_enrutamiento_tiene_limites(string carga, string plazo, bool valida)
    {
        Models.ReglaNegocio.Valida(Datos.Parametros(carga, plazo)).Should().Be(valida);
        var publicar = () => Datos.Regla(carga, plazo);
        if (valida)
        {
            publicar.Should().NotThrow();
        }
        else
        {
            publicar.Should().Throw<ArgumentException>();
        }
    }

    [Fact]
    public void Una_regla_lleva_exactamente_sus_dos_parametros()
    {
        var deMas = Datos.Parametros();
        deMas["otro"] = "1";

        Models.ReglaNegocio.Valida(null).Should().BeFalse();
        Models.ReglaNegocio.Valida(deMas).Should().BeFalse();
        var regla = Datos.Regla("7", "90");
        (regla.CargaMaxima, regla.PlazoAtencion, regla.Tipo)
            .Should()
            .Be((7, TimeSpan.FromMinutes(90), TipoRegla.Enrutamiento));
    }

    [Fact]
    public void El_colaborador_exige_agencia_si_atiende_en_una_y_no_cambia_de_o_a_asesor()
    {
        var jefe = new Models.Colaborador(Guid.NewGuid(), RolColaborador.JefeComercial);
        var asesor = new AsesorComercial(Guid.NewGuid());

        jefe.Actualizar("Nombre", RolColaborador.Marketing, null, Datos.Correo, [1]);
        var sinAgencia = () => jefe.Actualizar("Nombre", RolColaborador.Agencia, null, Datos.Correo, [1]);
        var aAsesor = () => jefe.Actualizar("Nombre", RolColaborador.Asesor, "A", Datos.Correo, [1]);
        var deAsesor = () => asesor.Actualizar("Nombre", RolColaborador.Marketing, null, Datos.Correo, [1]);

        jefe.Rol.Should().Be(RolColaborador.Marketing);
        sinAgencia.Should().Throw<ArgumentException>();
        aAsesor.Should().Throw<ArgumentException>();
        deAsesor.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Las_lineas_del_asesor_se_reemplazan_sin_repetir_y_suben_su_version()
    {
        var asesor = Datos.Asesor(lineas: ["MICRO", "CONSUMO"]);
        var version = asesor.Version;

        asesor.AtenderLineas(["CONSUMO", "VIVIENDA", "VIVIENDA"]);
        asesor.OcuparCupo();

        asesor.Productos.Should().Equal("CONSUMO", "VIVIENDA");
        asesor.Version.Should().Be(version + 2);
    }

    private static Models.Asignacion Activa()
    {
        var asignacion = Models.Asignacion.Nueva(Guid.NewGuid(), Ahora);
        Activar(asignacion);
        return asignacion;
    }

    private static void Activar(Models.Asignacion asignacion, EstadoLead estado = EstadoLead.Precalificado) =>
        asignacion.Activar(Guid.NewGuid(), Guid.NewGuid(), Datos.Linea, estado, Ahora, Espera);
}
