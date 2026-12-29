using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Shared.Agenda;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.Features.ConfirmarCita.V1;

public sealed record ConfirmarCitaComando(Guid IdCita) : ICommand<CitaDto>;

/// <summary>CU-08 flujo 3, pasos 33 a 35: <c>Cita.actualizarEstado(CONFIRMADA)</c>.</summary>
public sealed class ConfirmarCitaManejador(
    ICitaRepositorio citas,
    IAgenciaRepositorio agencias,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ConfirmarCitaComando, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ConfirmarCitaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var cita = await citas.ObtenerAsync(comando.IdCita, cancelacion).ConfigureAwait(false);
            if (cita is null)
            {
                return Errores.CitaNoEncontrada;
            }

            if (cita.Estado == EstadoCita.Confirmada)
            {
                return CitaDto.De(cita);
            }

            if (cita.Estado == EstadoCita.Atendida)
            {
                return Errores.CitaAtendida;
            }

            cita.ActualizarEstado(EstadoCita.Confirmada);
            await publicador
                .PublishAsync(
                    new CitaConfirmada(cita.IdCita, cita.IdLead, cita.Agencia, cita.FechaHora)
                    {
                        OcurridoEn = reloj.GetUtcNow(),
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            // Paso 35. Aunque la agencia se haya desactivado, la cita sigue siendo suya.
            var agencia = await agencias.ObtenerAsync(cita.Agencia, cancelacion).ConfigureAwait(false);
            await publicador
                .AvisarAsync("confirmada", agencia!, cita.FechaHora, reloj.GetUtcNow(), cancelacion)
                .ConfigureAwait(false);
            if (await citas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return CitaDto.De(cita);
            }
        }

        return Errores.Cambio;
    }
}
