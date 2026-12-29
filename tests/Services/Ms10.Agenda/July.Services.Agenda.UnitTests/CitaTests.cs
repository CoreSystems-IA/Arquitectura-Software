using July.Services.Agenda.Models;
using July.Services.Agenda.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.UnitTests;

public class CitaTests
{
    [Fact]
    public void C2_se_reserva_en_UTC_con_estado_RESERVADA()
    {
        var local = Datos.Horario().ToOffset(TimeSpan.FromHours(-5));

        var cita = Cita.Reservar(Guid.NewGuid(), Guid.NewGuid(), Datos.Agencia, local, Datos.Ahora);

        (cita.Estado, cita.FechaHora.Offset, cita.ReservadaEn, cita.Version)
            .Should()
            .Be((EstadoCita.Reservada, TimeSpan.Zero, Datos.Ahora, 0));
        cita.FechaHora.Should().Be(Datos.Horario());
    }

    [Theory]
    [InlineData(true, false, Datos.Agencia)]
    [InlineData(false, true, Datos.Agencia)]
    [InlineData(false, false, " ")]
    public void No_se_reserva_sin_identificadores_o_agencia(bool sinCita, bool sinLead, string agencia)
    {
        var reservar = () =>
            Cita.Reservar(
                sinCita ? Guid.Empty : Guid.NewGuid(),
                sinLead ? Guid.Empty : Guid.NewGuid(),
                agencia,
                Datos.Horario(),
                Datos.Ahora
            );

        reservar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void C2_reprogramar_y_confirmar_cambian_el_estado_una_vez()
    {
        var cita = Nueva();

        cita.Reprogramar(Datos.Horario().ToOffset(TimeSpan.FromHours(-5)));
        (cita.Estado, cita.Version).Should().Be((EstadoCita.Reservada, 0));

        cita.Reprogramar(Datos.Horario(6));
        (cita.Estado, cita.FechaHora, cita.Version).Should().Be((EstadoCita.Reprogramada, Datos.Horario(6), 1));

        cita.ActualizarEstado(EstadoCita.Confirmada);
        cita.ActualizarEstado(EstadoCita.Confirmada);
        (cita.Estado, cita.Version).Should().Be((EstadoCita.Confirmada, 2));
    }

    [Theory]
    [InlineData(EstadoCita.Reprogramada)]
    [InlineData(EstadoCita.Reservada)]
    public void Aqui_solo_se_confirma(EstadoCita estado)
    {
        var actualizar = () => Nueva().ActualizarEstado(estado);

        actualizar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("2027-01-05T10:00:00-05:00")]
    [InlineData("2027-01-05T15:00Z")]
    [InlineData("2027-01-05T16:00:00.000+01:00")]
    public void Las_zonas_de_un_mismo_instante_dan_el_mismo_horario(string texto)
    {
        FechaConZona.Leer(texto, out var fecha).Should().BeTrue();
        (fecha, fecha.Offset).Should().Be((Datos.Horario(), TimeSpan.Zero));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no-es-fecha")]
    [InlineData("2027-01-05T10:00:00")]
    [InlineData("2027-01-05")]
    [InlineData("2027-13-05T10:00:00Z")]
    [InlineData("05/01/2027 10:00Z")]
    public void Sin_zona_o_mal_formada_no_se_lee(string? texto) => FechaConZona.Leer(texto, out _).Should().BeFalse();

    [Fact]
    public void La_agencia_y_el_horario_guardan_sus_datos()
    {
        var sinNombre = () => new Models.Agencia("LOJA", " ", true);
        sinNombre.Should().Throw<ArgumentException>();
        var sinCodigo = () => new Models.Agencia(" ", "Matriz", true);
        sinCodigo.Should().Throw<ArgumentException>();

        var horario = new HorarioAgencia(
            "LOJA",
            Datos.Horario().ToOffset(TimeSpan.FromHours(-5)),
            Datos.Personal,
            Datos.Ahora
        );
        horario.FechaHora.Offset.Should().Be(TimeSpan.Zero);
    }

    private static Cita Nueva() =>
        Cita.Reservar(Guid.NewGuid(), Guid.NewGuid(), Datos.Agencia, Datos.Horario(), Datos.Ahora);
}
