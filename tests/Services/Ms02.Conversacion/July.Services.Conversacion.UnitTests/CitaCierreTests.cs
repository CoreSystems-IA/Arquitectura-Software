using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features.CerrarConversacion.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

/// <summary>SCRUM-46, CU-08 flujo 3: confirmar o cambiar la cita y cerrar la conversación.</summary>
public sealed partial class AtenderMensajeTests
{
    private static readonly Guid CitaRecordada = new("99999999-9999-9999-9999-999999999999");

    [Theory]
    [InlineData("Confirmo")]
    [InlineData("Sí, confirmo mi asistencia")]
    [InlineData("claro, asistiré")]
    public async Task Pasos_32_a_35_confirmar_tras_el_recordatorio_sin_perder_DERIVADA(string texto)
    {
        await RecordadoAsync();

        await _e.AtenderAsync(Datos.Recibido(texto));

        _e.Agenda.Confirmadas.Should().Equal(CitaRecordada);
        Ultimo.Contenido.Should().StartWith("Tu asistencia quedó confirmada: 05/01/2027 10:00");
        (Conversacion.Estado, Conversacion.PasoCita).Should().Be((EstadoConversacion.Derivada, (string?)null));
        var enviados = _e.Publicador.Enviados.Count();

        // Ya no se espera nada: lo siguiente es para el asesor.
        await _e.AtenderAsync(Datos.Recibido(texto));

        _e.Publicador.Enviados.Should().HaveCount(enviados);
        _e.Agenda.Confirmadas.Should().ContainSingle();
    }

    [Theory]
    [InlineData("No confirmo")]
    [InlineData("¿Confirmo?")]
    [InlineData("sí")]
    [InlineData("¿puedo cambiar la cita mañana a otra hora con mi hermano?")]
    public async Task Cualquier_otro_texto_va_al_asesor_como_hoy(string texto)
    {
        await RecordadoAsync();
        var enviados = _e.Publicador.Enviados.Count();

        await _e.AtenderAsync(Datos.Recibido(texto));

        _e.Agenda.Confirmadas.Should().BeEmpty();
        _e.Publicador.Enviados.Should().HaveCount(enviados);
        Conversacion.PasoCita.Should().Be(Pasos.CitaPorConfirmar);
    }

    [Fact]
    public async Task A7_cambiar_la_cita_elige_agencia_y_horario_y_vuelve_a_pedir_confirmacion()
    {
        await RecordadoAsync();

        await _e.AtenderAsync(Datos.Recibido("Cambiar la cita"));
        await _e.AtenderAsync(Datos.Recibido("Matriz Loja"));
        var horario = Ultimo.Opciones[^2];
        _e.Agenda.RechazoCita = new("MS10.HORARIO_OCUPADO", "Ese horario ya está reservado.");
        await _e.AtenderAsync(Datos.Recibido(horario));
        Conversacion.PasoCita.Should().Be(Pasos.CitaHorarios);
        _e.Agenda.RechazoCita = null;
        await _e.AtenderAsync(Datos.Recibido(horario));

        Ultimo.Contenido.Should().StartWith("Tu cita quedó reprogramada").And.EndWith("¿Confirmas tu asistencia?");
        Ultimo.Opciones.Should().Equal("Confirmo", "Cambiar la cita");
        _e.Agenda.Citas[CitaRecordada].Cita.FechaHora.Should().NotBe(AgendaDoble.Diez);
        Conversacion.Estado.Should().Be(EstadoConversacion.Derivada);

        await _e.AtenderAsync(Datos.Recibido("Confirmo"));
        _e.Agenda.Confirmadas.Should().Equal(CitaRecordada);
    }

    [Fact]
    public async Task Una_cita_que_MS10_ya_no_deja_confirmar_se_dice_y_no_se_insiste()
    {
        await RecordadoAsync();
        _e.Agenda.RechazoCita = new("MS10.CITA_ATENDIDA", "La cita ya se atendió.");

        await _e.AtenderAsync(Datos.Recibido("Confirmo"));

        Ultimo.Contenido.Should().Be("No pude confirmar la cita. La cita ya se atendió.");
        Conversacion.PasoCita.Should().BeNull();
    }

    [Fact]
    public async Task El_retiro_del_consentimiento_manda_sobre_la_cita()
    {
        await RecordadoAsync();

        await _e.AtenderAsync(Datos.Recibido("Quiero retirar mi consentimiento"));
        Conversacion.PasoCita.Should().BeNull();
        await _e.AtenderAsync(Datos.Recibido("Confirmo"));

        _e.Agenda.Confirmadas.Should().BeEmpty();
    }

    [Fact]
    public async Task Paso_51_el_cierre_cierra_la_conversacion_y_lo_siguiente_abre_otra()
    {
        await RecordadoAsync();
        var anterior = Conversacion;
        var cerrar = new CerrarConversacionManejador(_e.Conversaciones);

        (await cerrar.HandleAsync(new(anterior.IdConversacion), Cancelacion)).Exito.Should().BeTrue();
        (await cerrar.HandleAsync(new(anterior.IdConversacion), Cancelacion)).Exito.Should().BeTrue();
        (await cerrar.HandleAsync(new(Guid.NewGuid()), Cancelacion)).Fallo.Should().BeTrue();
        (anterior.Estado, anterior.PasoCita).Should().Be((EstadoConversacion.Cerrada, (string?)null));
        var enviados = _e.Publicador.Enviados.Count();
        (await RecordarAsync(TipoPlantilla.Recordatorio)).Should().BeFalse("llegó después del cierre");
        _e.Publicador.Enviados.Should().HaveCount(enviados);

        await _e.AtenderAsync(Datos.Recibido("hola"));

        _e.Conversaciones.Conversaciones.Should().HaveCount(2);
        anterior.Estado.Should().Be(EstadoConversacion.Cerrada);
        _e.Agenda.Confirmadas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoLead.Perdido)]
    [InlineData(EstadoLead.Desembolsado)]
    public async Task Un_recordatorio_de_un_lead_cerrado_no_sale_aunque_el_cierre_no_haya_llegado(EstadoLead estado)
    {
        await RecordadoAsync();
        _e.Leads.Leidos[LeadsDoble.IdLead] = new LeadLeido(Conversacion.IdConversacion, Datos.Micro.Codigo, estado);

        (await RecordarAsync(TipoPlantilla.Recordatorio)).Should().BeFalse();
    }

    [Fact]
    public async Task Con_MS10_caido_en_DERIVADA_pide_repetir_sin_perder_lo_que_esperaba()
    {
        await RecordadoAsync();
        var opciones = await _e.Conversaciones.OpcionesOfrecidasAsync(Conversacion.IdConversacion, Cancelacion);
        var mensaje = Datos.Recibido("Confirmo");

        (await AvisarFalloAsync(mensaje)).Should().BeTrue();

        Ultimo.Contenido.Should().StartWith("No pude completar tu pedido.");
        Ultimo.Opciones.Should().Equal(opciones);
        (Conversacion.Estado, Conversacion.PasoCita).Should().Be((EstadoConversacion.Derivada, Pasos.CitaPorConfirmar));

        await _e.AtenderAsync(mensaje);

        _e.Agenda.Confirmadas.Should().Equal(CitaRecordada);
    }

    private async Task RecordadoAsync()
    {
        await DerivadaConLeadAsync();
        _e.Plantillas.Plantillas.Add(Datos.Plantilla(TipoPlantilla.Recordatorio, TextoRecordatorio));
        _e.Agenda.Citas[CitaRecordada] = (LeadsDoble.IdLead, new CitaRespuesta("LOJA", AgendaDoble.Diez));
        (await RecordarAsync(TipoPlantilla.Recordatorio)).Should().BeTrue();
        Conversacion.PasoCita.Should().Be(Pasos.CitaPorConfirmar);
    }
}
