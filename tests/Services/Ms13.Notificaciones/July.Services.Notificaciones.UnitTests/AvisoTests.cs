using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Models;
using July.Services.Notificaciones.Shared.Clients;
using July.Services.Notificaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;

namespace July.Services.Notificaciones.UnitTests;

public class AvisoTests
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(30);

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true, true, null, "texto")]
    [InlineData(false, false, null, "texto")]
    [InlineData(true, false, null, " ")]
    [InlineData(true, false, "DEMASIADO-LARGA", "texto")]
    public void Un_aviso_sin_un_solo_destino_contenido_o_agencia_valida_no_se_crea(
        bool conRol,
        bool conColaborador,
        string? agencia,
        string contenido
    )
    {
        var crear = () =>
            Aviso.Crear(
                Guid.NewGuid(),
                conRol ? RolColaborador.Agencia : null,
                conColaborador ? Datos.Asesor : null,
                agencia,
                contenido,
                Datos.Ahora
            );

        crear.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(Aviso.LargoContenido, true)]
    [InlineData(Aviso.LargoContenido + 1, false)]
    public void El_contenido_tiene_un_largo_maximo(int largo, bool cabe) =>
        Aviso.EsValido(RolColaborador.Asesor, null, null, new string('a', largo)).Should().Be(cabe);

    [Fact]
    public void La_espera_se_duplica_y_al_tope_queda_FALLIDO()
    {
        var aviso = Datos.Aviso();
        var esperas = new List<TimeSpan>();
        for (var i = 0; i < 4; i++)
        {
            aviso.Fallar("X", 5, Espera, Datos.Ahora);
            esperas.Add(aviso.ProximoIntento!.Value - Datos.Ahora);
        }

        esperas.Select(e => e.TotalSeconds).Should().Equal(30, 60, 120, 240);
        aviso.Toca(Datos.Ahora).Should().BeFalse();
        aviso.Toca(Datos.Ahora + esperas[^1]).Should().BeTrue();

        var ultimo = aviso.Fallar("X", 5, Espera, Datos.Ahora);

        (ultimo.Intento, ultimo.Resultado, ultimo.Motivo).Should().Be((5, EstadoAviso.Fallido, "X"));
        (aviso.Estado, aviso.ProximoIntento).Should().Be((EstadoAviso.Fallido, (DateTimeOffset?)null));
    }

    [Fact]
    public void Reclamado_no_toca_hasta_que_vence_y_enviado_ya_no()
    {
        var aviso = Datos.Aviso();
        aviso.Reclamar(Datos.Ahora.AddMinutes(2));

        aviso.Toca(Datos.Ahora).Should().BeFalse();
        aviso.Toca(Datos.Ahora.AddMinutes(2)).Should().BeTrue();

        var envio = aviso.Enviado(Datos.Ahora);

        (envio.Intento, envio.Resultado, envio.Motivo).Should().Be((1, EstadoAviso.Enviado, (string?)null));
        aviso.Toca(DateTimeOffset.MaxValue).Should().BeFalse();
        aviso.Version.Should().Be(2);
    }

    [Fact]
    public void El_texto_de_lo_que_se_envia_no_lleva_el_contenido()
    {
        new AvisoSaliente(Guid.Empty, null, Datos.Asesor, null, "secreto").ToString().Should().NotContain("secreto");
    }

    [Theory]
    [InlineData("Development", false, 1, false)]
    [InlineData("Development", true, 0, false)]
    [InlineData("Production", false, 0, false)]
    [InlineData("Development", false, 0, true)]
    public async Task El_simulador_falla_cuando_se_le_pide_y_siempre_en_produccion(
        string entorno,
        bool siempre,
        int iniciales,
        bool sale
    )
    {
        var host = new HostingEnvironment { EnvironmentName = entorno };
        var simulado = new NotificacionesSimuladas(
            Options.Create(
                new OpcionesNotificacionesSimuladas { FallarSiempre = siempre, FallosIniciales = iniciales }
            ),
            host
        );
        var aviso = new AvisoSaliente(Guid.NewGuid(), RolColaborador.Asesor, null, null, Datos.Contenido);

        var enviar = () => simulado.EnviarAsync(aviso, Cancelacion);

        if (sale)
        {
            await enviar();
            simulado.Enviados.Should().ContainKey(aviso.IdAviso);
        }
        else
        {
            await enviar.Should().ThrowAsync<ServicioNotificacionesNoDisponibleException>();
            simulado.Enviados.Should().BeEmpty();
        }
    }
}
