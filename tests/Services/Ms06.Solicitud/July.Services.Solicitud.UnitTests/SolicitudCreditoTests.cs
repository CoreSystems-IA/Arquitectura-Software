using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Models;
using July.Services.Solicitudes.TestShared;

namespace July.Services.Solicitudes.UnitTests;

public class SolicitudCreditoTests
{
    private static readonly Func<decimal?, int?, Task<string?>> Vale = (_, _) => Task.FromResult<string?>(null);
    private static readonly Func<decimal?, int?, Task<string?>> NoVale = (_, _) => Task.FromResult<string?>("fuera");

    [Fact]
    public void Paso_2_abre_en_captura()
    {
        var solicitud = Datos.Solicitud();

        solicitud.Estado.Should().Be(EstadoSolicitud.EnCaptura);
        solicitud.LineaCodigo.Should().Be("MICRO");
        (solicitud.Monto, solicitud.Plazo, solicitud.Destino).Should().Be((null, null, null));
        solicitud.CampoPendiente(Datos.Identidad).Should().Be(CampoSolicitud.Monto);
    }

    [Fact]
    public async Task Pasos_4_12_y_22_piden_los_campos_en_el_orden_del_prototipo()
    {
        var solicitud = Datos.Solicitud();
        var identidad = IdentidadProspecto.Ninguna;
        var vistos = new List<CampoSolicitud>();
        while (solicitud.CampoPendiente(identidad) is { } campo)
        {
            vistos.Add(campo);
            identidad = campo switch
            {
                CampoSolicitud.Nombres => identidad with { Nombres = "Ana Prueba" },
                CampoSolicitud.Cedula => identidad with { Cedula = "0100000009" },
                CampoSolicitud.Correo => identidad with { Correo = "ana@prueba.ec" },
                CampoSolicitud.Telefono => identidad with { Telefono = "0990000001" },
                _ => identidad,
            };
            if (campo is not (>= CampoSolicitud.Nombres and <= CampoSolicitud.Telefono))
            {
                var valor = campo switch
                {
                    CampoSolicitud.Plazo => "12",
                    CampoSolicitud.Destino or CampoSolicitud.ActividadEconomica => "tienda",
                    _ => "1000",
                };
                await solicitud.RegistrarDatoAsync(campo, valor, Vale);
            }
        }

        vistos.Should().Equal(Enum.GetValues<CampoSolicitud>());
    }

    [Fact]
    public async Task Pasos_8_9_26_y_27_guardan_los_datos_declarados()
    {
        var solicitud = await Datos.CompletaAsync();

        (solicitud.Monto, solicitud.Plazo, solicitud.Destino).Should().Be((5000m, 24, "Capital de trabajo"));
        (solicitud.IngresosMensuales, solicitud.IngresosOrigen).Should().Be((1400m, OrigenDato.Declarado));
        (solicitud.ActividadEconomica, solicitud.ActividadOrigen)
            .Should()
            .Be(("Tienda de abarrotes", OrigenDato.Declarado));
    }

    [Theory]
    [InlineData(CampoSolicitud.Monto, "mucho", "Necesito el monto en números, por ejemplo 5000.")]
    [InlineData(CampoSolicitud.Plazo, "pronto", "Dime el plazo en meses, por ejemplo 24.")]
    [InlineData(CampoSolicitud.Destino, "  ab ", "Cuéntame en pocas palabras para qué usarás el crédito.")]
    [InlineData(CampoSolicitud.IngresosMensuales, "0", "Necesito tus ingresos mensuales en números, por ejemplo 1400.")]
    [InlineData(
        CampoSolicitud.ActividadEconomica,
        "ab",
        "Cuéntame a qué te dedicas, por ejemplo «tienda de abarrotes»."
    )]
    public async Task A2_un_dato_ilegible_da_el_motivo_y_no_se_guarda(CampoSolicitud campo, string valor, string motivo)
    {
        var solicitud = Datos.Solicitud();

        (await solicitud.RegistrarDatoAsync(campo, valor, Vale)).Should().Be(motivo);

        (solicitud.Monto, solicitud.Plazo, solicitud.Destino, solicitud.IngresosMensuales, solicitud.ActividadEconomica)
            .Should()
            .Be((null, null, null, null, null));
    }

    [Theory]
    [InlineData(CampoSolicitud.Destino, 3, true)]
    [InlineData(CampoSolicitud.Destino, 300, true)]
    [InlineData(CampoSolicitud.Destino, 301, false)]
    [InlineData(CampoSolicitud.ActividadEconomica, 3, true)]
    [InlineData(CampoSolicitud.ActividadEconomica, 150, true)]
    [InlineData(CampoSolicitud.ActividadEconomica, 151, false)]
    public async Task Los_textos_tienen_largo_minimo_y_maximo(CampoSolicitud campo, int largo, bool vale)
    {
        var motivo = await Datos.Solicitud().RegistrarDatoAsync(campo, new string('a', largo), Vale);

        (motivo is null).Should().Be(vale);
    }

    [Fact]
    public async Task C1_monto_y_plazo_se_validan_con_la_linea_y_conservan_lo_anterior()
    {
        var solicitud = await Datos.CompletaAsync();
        var consultas = new List<(decimal?, int?)>();
        Task<string?> Regla(decimal? monto, int? plazo)
        {
            consultas.Add((monto, plazo));
            return NoVale(monto, plazo);
        }

        (await solicitud.RegistrarDatoAsync(CampoSolicitud.Monto, "9", Regla)).Should().Be("fuera");
        (await solicitud.RegistrarDatoAsync(CampoSolicitud.Plazo, "9", Regla)).Should().Be("fuera");
        (await solicitud.RegistrarDatoAsync(CampoSolicitud.Plazo, "nunca", Regla)).Should().Be("fuera");

        (solicitud.Monto, solicitud.Plazo).Should().Be((5000m, 24));
        consultas.Should().Equal((9m, null), (null, 9), (null, 0));
    }

    [Theory]
    [InlineData(CampoSolicitud.Nombres)]
    [InlineData(CampoSolicitud.Cedula)]
    [InlineData(CampoSolicitud.Correo)]
    [InlineData(CampoSolicitud.Telefono)]
    public async Task La_identidad_no_se_registra_aqui(CampoSolicitud campo)
    {
        var registrar = () => Datos.Solicitud().RegistrarDatoAsync(campo, "x", Vale);

        await registrar.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Paso_28_resume_con_el_texto_del_prototipo()
    {
        var solicitud = await Datos.CompletaAsync();

        solicitud
            .Resumir("Microcrédito", Datos.Identidad)
            .Should()
            .Be(
                "Línea: Microcrédito\nMonto: 5.000,00 USD\nPlazo: 24 meses\nDestino: Capital de trabajo\n"
                    + "Nombres: Ana Prueba\nCédula: 0100000009\nCorreo: ana@prueba.ec\nTeléfono: 0990000001\n"
                    + "Ingresos mensuales: 1.400,00 USD\nActividad: Tienda de abarrotes"
            );
    }

    [Fact]
    public async Task No_resume_una_captura_incompleta()
    {
        var sinDatos = () => Datos.Solicitud().Resumir("x", Datos.Identidad);
        var completa = await Datos.CompletaAsync();
        var sinIdentidad = () => completa.Resumir("x", IdentidadProspecto.Ninguna);

        sinDatos.Should().Throw<InvalidOperationException>();
        sinIdentidad.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task Paso_32_confirma_y_ya_no_admite_cambios()
    {
        var solicitud = await Datos.CompletaAsync();

        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);

        solicitud.Estado.Should().Be(EstadoSolicitud.Confirmada);
        var confirmar = () => solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
        confirmar.Should().Throw<InvalidOperationException>();
        var registrar = () => solicitud.RegistrarDatoAsync(CampoSolicitud.Monto, "600", Vale);
        await registrar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task No_confirma_incompleta_ni_pasa_a_otro_estado()
    {
        var incompleta = () => Datos.Solicitud().ActualizarEstado(EstadoSolicitud.Confirmada);
        var completa = await Datos.CompletaAsync();
        var aprobar = () => completa.ActualizarEstado(EstadoSolicitud.Aprobada);

        incompleta.Should().Throw<InvalidOperationException>();
        aprobar.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task A9_en_captura_borra_lo_que_no_cabe(bool montoVale, bool plazoVale)
    {
        var solicitud = await Datos.CompletaAsync();

        solicitud.CambiarLinea("VIVIENDA", montoVale, plazoVale);

        solicitud.LineaCodigo.Should().Be("VIVIENDA");
        solicitud.Monto.Should().Be(montoVale ? 5000m : null);
        solicitud.Plazo.Should().Be(plazoVale ? 24 : null);
    }

    [Fact]
    public async Task A9_confirmada_conserva_los_datos()
    {
        var solicitud = await Datos.CompletaAsync();
        solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);

        solicitud.CambiarLinea("VIVIENDA", false, false);

        (solicitud.LineaCodigo, solicitud.Monto, solicitud.Plazo).Should().Be(("VIVIENDA", 5000m, 24));
    }
}
