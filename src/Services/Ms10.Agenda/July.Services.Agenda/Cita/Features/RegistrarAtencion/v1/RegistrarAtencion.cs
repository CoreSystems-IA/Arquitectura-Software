using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Shared.Agenda;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.Features.RegistrarAtencion.V1;

/// <summary><c>Agencia</c> es el claim del token: cada quien registra solo las de la suya.</summary>
public sealed record RegistrarAtencionComando(Guid IdCita, string? Agencia, Guid IdColaborador) : ICommand<CitaDto>;

/// <summary>CU-08 flujo 3, pasos 36 a 38: <c>Cita.actualizarEstado(ATENDIDA)</c>.</summary>
public sealed class RegistrarAtencionManejador(ICitaRepositorio citas, IEventPublisher publicador, TimeProvider reloj)
    : ICommandHandler<RegistrarAtencionComando, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(RegistrarAtencionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.IdColaborador == Guid.Empty)
        {
            return Error.Prohibido("MS10.SIN_COLABORADOR", "El token no identifica a un colaborador.");
        }

        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var cita = await citas.ObtenerAsync(comando.IdCita, cancelacion).ConfigureAwait(false);
            if (cita is null)
            {
                return Errores.CitaNoEncontrada;
            }

            if (cita.Agencia != comando.Agencia)
            {
                return Errores.OtraAgencia;
            }

            if (cita.Estado == EstadoCita.Atendida)
            {
                return CitaDto.De(cita);
            }

            var ahora = reloj.GetUtcNow();
            if (cita.FechaHora > ahora)
            {
                return Errores.AunNoEsLaHora;
            }

            cita.ActualizarEstado(EstadoCita.Atendida);
            await publicador
                .PublishAsync(
                    new CitaAtendida(cita.IdCita, cita.IdLead, cita.Agencia, cita.FechaHora, comando.IdColaborador)
                    {
                        OcurridoEn = ahora,
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await citas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return CitaDto.De(cita);
            }
        }

        return Errores.Cambio;
    }
}
