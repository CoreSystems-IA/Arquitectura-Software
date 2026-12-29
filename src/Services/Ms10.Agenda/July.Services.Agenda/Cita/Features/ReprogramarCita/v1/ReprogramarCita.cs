using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using July.Services.Shared.Agenda;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.Features.ReprogramarCita.V1;

public sealed record ReprogramarCitaPeticion(string? FechaHora);

public sealed record ReprogramarCitaComando(Guid IdCita, DateTimeOffset FechaHora) : ICommand<CitaDto>;

public sealed class ReprogramarCitaValidador : AbstractValidator<ReprogramarCitaPeticion>
{
    public ReprogramarCitaValidador() =>
        RuleFor(p => p.FechaHora).Must(t => FechaConZona.Leer(t, out _)).WithMessage("Fecha y hora con zona.");
}

/// <summary>CU-08 flujo 3, paso 35g: <c>Cita.reprogramar</c>. El horario anterior queda libre.</summary>
public sealed class ReprogramarCitaManejador(
    ICitaRepositorio citas,
    IAgenciaRepositorio agencias,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ReprogramarCitaComando, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ReprogramarCitaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var fecha = comando.FechaHora;
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var cita = await citas.ObtenerAsync(comando.IdCita, cancelacion).ConfigureAwait(false);
            if (cita is null)
            {
                return Errores.CitaNoEncontrada;
            }

            if (cita.FechaHora == fecha)
            {
                return CitaDto.De(cita);
            }

            if (cita.Estado == EstadoCita.Atendida)
            {
                return Errores.CitaAtendida;
            }

            var ahora = reloj.GetUtcNow();
            var (error, agencia) = await agencias
                .RevisarAsync(cita.Agencia, fecha, ahora, cancelacion)
                .ConfigureAwait(false);
            if (error is not null)
            {
                return error;
            }

            if (await citas.EnHorarioAsync(cita.Agencia, fecha, cancelacion).ConfigureAwait(false) is { } ocupante)
            {
                // La propia cita: otra petición igual la movió entre las dos lecturas.
                if (ocupante.IdCita != cita.IdCita)
                {
                    return Errores.HorarioOcupado;
                }

                return CitaDto.De(ocupante);
            }

            cita.Reprogramar(fecha);
            await publicador
                .PublishAsync(
                    new CitaReprogramada(cita.IdCita, cita.IdLead, cita.Agencia, cita.FechaHora) { OcurridoEn = ahora },
                    cancelacion
                )
                .ConfigureAwait(false);
            await publicador
                .AvisarAsync("reprogramada", agencia!, cita.FechaHora, ahora, cancelacion)
                .ConfigureAwait(false);
            if (await citas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return CitaDto.De(cita);
            }
        }

        return Errores.Cambio;
    }
}
