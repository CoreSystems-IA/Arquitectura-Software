using July.Services.Entrega.Models;
using July.Services.Entrega.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Entrega.UnitTests;

public class ReglaNegocioTests
{
    [Theory]
    [InlineData("APTO", "A_REVISAR", "0", true)]
    [InlineData("APTO+CITA,A_REVISAR+CITA", "APTO,A_REVISAR,NO_APTO", "10", true)]
    [InlineData("APTO", "A_REVISAR", "11", false)]
    [InlineData("APTO", "A_REVISAR", "-1", false)]
    [InlineData("APTO", "A_REVISAR", "dos", false)]
    [InlineData("", "A_REVISAR", "2", false)]
    [InlineData("APTO", "OTRO", "2", false)]
    [InlineData("apto", "A_REVISAR", "2", false)]
    [InlineData("APTO, A_REVISAR", "A_REVISAR", "2", false)]
    [InlineData("+CITA", "A_REVISAR", "2", false)]
    [InlineData("APTO,", "A_REVISAR", "2", false)]
    public void La_gramatica_de_los_criterios(string caliente, string tibio, string maximo, bool valida) =>
        Models.ReglaNegocio.Valida(Datos.Criterios(caliente, tibio, maximo)).Should().Be(valida);

    [Fact]
    public void Faltan_sobran_o_no_hay_parametros_no_es_valida()
    {
        var sobra = Datos.Criterios();
        sobra["frio"] = "NO_APTO";
        var falta = Datos.Criterios();
        falta.Remove("tibio");
        var publicar = () => Models.ReglaNegocio.Publicar(Guid.NewGuid(), "v1", falta, Datos.Jefe, Datos.Ahora);

        Models.ReglaNegocio.Valida(sobra).Should().BeFalse();
        Models.ReglaNegocio.Valida(falta).Should().BeFalse();
        Models.ReglaNegocio.Valida(null).Should().BeFalse();
        publicar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(ResultadoPrecalificacion.Apto, true, Prioridad.Caliente)]
    [InlineData(ResultadoPrecalificacion.Apto, false, Prioridad.Tibio)]
    [InlineData(ResultadoPrecalificacion.ARevisar, true, Prioridad.Tibio)]
    [InlineData(ResultadoPrecalificacion.NoApto, true, Prioridad.Frio)]
    public void Caliente_tibio_y_el_resto_frio(ResultadoPrecalificacion resultado, bool cita, Prioridad esperada) =>
        Datos.Regla().Calcular(resultado, cita).Should().Be(esperada);
}

public class FichaLeadTests
{
    private static readonly DateTimeOffset Ahora = Datos.Ahora;

    [Fact]
    public void Solo_APTO_y_A_REVISAR_entregan_un_lead_nuevo()
    {
        var noApto = FichaLead.Nueva(Guid.NewGuid());
        var revisar = FichaLead.Nueva(Guid.NewGuid());

        noApto.Precalificar(Datos.Precalificado(resultado: ResultadoPrecalificacion.NoApto), Ahora).Should().BeTrue();
        revisar.Precalificar(Datos.Precalificado(resultado: ResultadoPrecalificacion.ARevisar), Ahora);

        // Sin entrega también queda pendiente: hay que mirar el consentimiento, porque trae datos personales.
        (noApto.Entregar, noApto.ProximoIntento).Should().Be((false, Ahora));
        (revisar.Entregar, revisar.ProximoIntento).Should().Be((true, Ahora));
    }

    [Fact]
    public void Un_NO_APTO_posterior_actualiza_la_ficha_ya_entregada()
    {
        var ficha = Entregada();

        ficha.Precalificar(
            Datos.Precalificado(resultado: ResultadoPrecalificacion.NoApto, en: Ahora.AddMinutes(1)),
            Ahora
        );

        (ficha.Resultado, ficha.ProximoIntento).Should().Be((ResultadoPrecalificacion.NoApto, Ahora));
    }

    [Fact]
    public void Un_APTO_atrasado_entrega_sin_pisar_el_resultado_mas_nuevo()
    {
        var ficha = FichaLead.Nueva(Guid.NewGuid());
        ficha.Precalificar(Datos.Precalificado(resultado: ResultadoPrecalificacion.NoApto), Ahora);

        var cambio = ficha.Precalificar(Datos.Precalificado(en: Ahora.AddMinutes(-1)), Ahora);

        cambio.Should().BeTrue();
        (ficha.Entregar, ficha.Resultado, ficha.ProximoIntento)
            .Should()
            .Be((true, ResultadoPrecalificacion.NoApto, Ahora));
    }

    [Fact]
    public void Un_aviso_repetido_o_viejo_no_cambia_nada()
    {
        var evento = Datos.Precalificado();
        var ficha = FichaLead.Nueva(evento.IdLead);
        ficha.Precalificar(evento, Ahora);
        var revision = ficha.Revision;

        ficha.Precalificar(evento, Ahora).Should().BeFalse();
        ficha.RegistrarCita(Guid.NewGuid(), "LOJA", Ahora, Ahora, Ahora).Should().BeTrue();
        ficha.RegistrarCita(Guid.NewGuid(), "CUENCA", Ahora, Ahora.AddSeconds(-1), Ahora).Should().BeFalse();
        ficha.RegistrarAsesor(Datos.Jefe, Ahora).Should().BeTrue();
        ficha.RegistrarAsesor(Guid.NewGuid(), Ahora.AddSeconds(-1)).Should().BeFalse();

        (ficha.Agencia, ficha.IdAsesor, ficha.Revision).Should().Be(("LOJA", (Guid?)Datos.Jefe, revision + 2));
    }

    [Fact]
    public void La_cita_antes_de_la_precalificacion_no_entrega_pero_cuenta_para_la_prioridad()
    {
        var ficha = FichaLead.Nueva(Guid.NewGuid());
        ficha.RegistrarCita(Guid.NewGuid(), "LOJA", Ahora, Ahora, Ahora);
        ficha.ProximoIntento.Should().BeNull();

        ficha.Precalificar(Datos.Precalificado(), Ahora);
        ficha.Priorizar(Datos.Regla()).Should().BeTrue();

        ficha.Prioridad.Should().Be(Prioridad.Caliente);
    }

    [Fact]
    public void Sin_reactivaciones_queda_FRIO_hasta_que_el_prospecto_confirme()
    {
        var regla = Datos.Regla();
        var ficha = FichaLead.Nueva(Guid.NewGuid());
        ficha.Precalificar(Datos.Precalificado(), Ahora);
        ficha.RegistrarCita(Guid.NewGuid(), "LOJA", Ahora.AddDays(5), Ahora, Ahora);
        ficha.Priorizar(regla);
        ficha.Prioridad.Should().Be(Prioridad.Caliente);

        ficha.AgotarReactivaciones(Ahora.AddDays(1), Ahora).Should().BeTrue();
        ficha.AgotarReactivaciones(Ahora.AddDays(1), Ahora).Should().BeFalse();
        ficha.Priorizar(regla).Should().BeTrue();
        ficha.RegistrarCita(Guid.NewGuid(), "LOJA", Ahora.AddDays(9), Ahora.AddDays(2), Ahora);
        ficha.Priorizar(regla);
        ficha.Prioridad.Should().Be(Prioridad.Frio);

        ficha.ConfirmarCita(Ahora.AddDays(3), Ahora);
        ficha.Priorizar(regla).Should().BeTrue();
        ficha.Prioridad.Should().Be(Prioridad.Caliente);
    }

    [Fact]
    public void Priorizar_sin_criterios_o_sin_cambios_devuelve_false()
    {
        var ficha = Entregada();
        var regla = Datos.Regla();

        ficha.Priorizar(null).Should().BeFalse();
        FichaLead.Nueva(Guid.NewGuid()).Priorizar(regla).Should().BeFalse();
        ficha.Priorizar(regla).Should().BeTrue();
        ficha.Priorizar(regla).Should().BeFalse();
        ficha.Priorizar(Datos.Regla()).Should().BeTrue("otra regla también es otra decisión");
    }

    [Fact]
    public void La_espera_se_duplica_hasta_una_hora()
    {
        var ficha = Entregada();
        var esperas = new List<double>();
        for (var i = 0; i < 10; i++)
        {
            ficha.Reintentar(Ahora);
            esperas.Add((ficha.ProximoIntento!.Value - Ahora).TotalSeconds);
        }

        esperas.Should().StartWith([30, 60, 120]).And.EndWith([3600, 3600]);
        ficha.Pendiente(Ahora).Should().BeFalse();
    }

    [Fact]
    public void Sin_consentimiento_no_quedan_datos_personales_y_los_faltantes_se_listan()
    {
        var ficha = Entregada();
        ficha.Generar(
            "PJL-X",
            Datos.Necesidad,
            EstadoLead.Precalificado,
            new(Datos.Nombres, Datos.Cedula, null, null, CondicionSocio.PorVerificar, null, null),
            null,
            null,
            Ahora
        );
        ficha.DatosFaltantes.Should().Equal("telefono", "correo", "simulacion");
        ficha.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);

        ficha.Descartar();

        object?[] personales =
        [
            ficha.CondicionSocio,
            ficha.Edad,
            ficha.ActividadRegistrada,
            ficha.ActividadEconomica,
            ficha.ActividadOrigen,
            ficha.IngresosMensuales,
            ficha.IngresosOrigen,
            ficha.Destino,
            ficha.Monto,
            ficha.CapacidadPago,
            ficha.FactoresJson,
            ficha.CuotaMensual,
            ficha.TotalPagar,
        ];
        personales.Should().OnlyContain(dato => dato == null);

        (ficha.Nombres, ficha.Cedula, ficha.Necesidad, ficha.GeneradaEn, ficha.ProximoIntento)
            .Should()
            .Be((null, null, null, null, null));
    }

    private static FichaLead Entregada()
    {
        var ficha = FichaLead.Nueva(Guid.NewGuid());
        ficha.Precalificar(Datos.Precalificado(lead: ficha.IdLead), Ahora);
        return ficha;
    }
}
