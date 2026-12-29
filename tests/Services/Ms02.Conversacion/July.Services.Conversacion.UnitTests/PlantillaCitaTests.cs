using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.EnviarPlantillaCita.V1;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>CU-08 flujo 3, pasos 28 a 31 y 35e a 38e.</summary>
public sealed partial class AtenderMensajeTests
{
    private const string TextoRecordatorio = "Hola, {nombre}. Cita {fechaCita} en {agencia}. Lleva: {documentos}.";

    [Theory]
    [InlineData(TipoPlantilla.Recordatorio)]
    [InlineData(TipoPlantilla.Reactivacion)]
    public async Task La_plantilla_de_la_cita_sale_aunque_este_DERIVADA_sin_cambiar_el_estado(TipoPlantilla tipo)
    {
        await DerivadaConLeadAsync();
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(tipo, TextoRecordatorio, opciones: ["Confirmo mi asistencia"]));

        (await RecordarAsync(tipo)).Should().BeTrue();

        Ultimo.Tipo.Should().Be(TipoMensaje.Plantilla);
        Ultimo
            .Contenido.Should()
            .Be("Hola, Ana. Cita 05/01/2027 a las 10:00 en Matriz Loja. Lleva: Cédula; Planilla de luz.");
        Ultimo.Opciones.Should().Equal("Confirmo mi asistencia");
        Conversacion.Estado.Should().Be(EstadoConversacion.Derivada);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Sin_consentimiento_o_cerrada_no_se_le_escribe(bool consiente, bool cerrada)
    {
        await DerivadaConLeadAsync();
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.Recordatorio, TextoRecordatorio));
        _e.Prospectos.Consentimiento = consiente;
        if (cerrada)
        {
            typeof(Models.Conversacion)
                .GetProperty(nameof(Models.Conversacion.Estado))!
                .SetValue(Conversacion, EstadoConversacion.Cerrada);
        }

        var eventos = _e.Publicador.Eventos.Count;

        (await RecordarAsync(TipoPlantilla.Recordatorio)).Should().BeFalse();

        _e.Publicador.Eventos.Should().HaveCount(eventos);
    }

    [Fact]
    public async Task Sin_plantilla_avisa_al_administrador_y_nada_al_prospecto()
    {
        await DerivadaConLeadAsync();
        var enviados = _e.Publicador.Enviados.Count();

        (await RecordarAsync(TipoPlantilla.Reactivacion)).Should().BeFalse();

        _e.Publicador.Enviados.Should().HaveCount(enviados);
        _e.Publicador.Avisos.Should()
            .ContainSingle(a => a.RolDestino == RolColaborador.Administrador)
            .Which.Contenido.Should()
            .Contain("REACTIVACION")
            .And.NotContain(Datos.Telefono);
    }

    private async Task DerivadaConLeadAsync()
    {
        await RegistradoAsync();
        SembrarSocio();
        Conversacion.Traspasar(Guid.NewGuid());
        _e.Leads.Leidos[LeadsDoble.IdLead] = new LeadLeido(Conversacion.IdConversacion, Datos.Micro.Codigo);
    }

    private static readonly Guid IdCita = CitaRecordada;

    private async Task<bool> RecordarAsync(TipoPlantilla tipo) =>
        (
            await new EnviarPlantillaCitaManejador(
                _e.Conversaciones,
                _e.Plantillas,
                _e.Parametros,
                _e.Prospectos,
                _e.Leads,
                _e.Agenda,
                _e.Catalogo,
                new Salida(_e.Publicador, _e.Prospectos, Datos.Cifrador, _e.Reloj),
                _e.Publicador,
                new RelojDoble { Fijo = AgendaDoble.Diez.AddDays(-1) }
            ).HandleAsync(new(tipo, LeadsDoble.IdLead, "LOJA", AgendaDoble.Diez, IdCita), Cancelacion)
        ).Valor;
}
