using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;
using July.Services.Shared.Agenda;

namespace July.Services.Agenda.Features.ReservarCita.V1;

public sealed record ReservarCitaPeticion(Guid? IdCita, Guid? IdLead, string? Agencia, string? FechaHora);

/// <summary>El identificador lo elige quien llama: reintentar no duplica.</summary>
public sealed record ReservarCitaComando(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora)
    : ICommand<CitaDto>;

public sealed class ReservarCitaValidador : AbstractValidator<ReservarCitaPeticion>
{
    private const string Obligatorio = "Es obligatorio.";

    public ReservarCitaValidador()
    {
        RuleFor(p => p.IdCita).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(p => p.IdLead).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(p => p.Agencia)
            .Must(a => a is { Length: > 0 and <= Models.Agencia.LargoCodigo })
            .WithMessage(Obligatorio);
        RuleFor(p => p.FechaHora).Must(t => FechaConZona.Leer(t, out _)).WithMessage("Fecha y hora con zona.");
    }
}

/// <summary>CU-08 flujo 2, pasos 82 a 84.</summary>
public sealed class ReservarCitaManejador(
    ICitaRepositorio citas,
    IAgenciaRepositorio agencias,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ReservarCitaComando, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ReservarCitaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var (id, lead, codigo, fecha) = (comando.IdCita, comando.IdLead, comando.Agencia, comando.FechaHora);
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            if (await citas.ObtenerAsync(id, cancelacion).ConfigureAwait(false) is { } previa)
            {
                return Repetida(previa, comando);
            }

            var ahora = reloj.GetUtcNow();
            var (error, agencia) = await agencias.RevisarAsync(codigo, fecha, ahora, cancelacion).ConfigureAwait(false);
            if (error is not null)
            {
                return error;
            }

            if (await citas.EnHorarioAsync(codigo, fecha, cancelacion).ConfigureAwait(false) is { } ocupante)
            {
                // Puede ser la misma petición, que se guardó entre las dos lecturas.
                return ocupante.IdCita == id ? Repetida(ocupante, comando) : Errores.HorarioOcupado;
            }

            var cita = Cita.Reservar(id, lead, codigo, fecha, ahora);
            citas.Agregar(cita);
            await publicador
                .PublishAsync(new CitaReservada(id, lead, codigo, cita.FechaHora) { OcurridoEn = ahora }, cancelacion)
                .ConfigureAwait(false);
            await publicador
                .AvisarAsync("reservada", agencia!, cita.FechaHora, ahora, cancelacion)
                .ConfigureAwait(false);
            if (await citas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return CitaDto.De(cita);
            }
        }

        return Errores.Cambio;
    }

    private static Result<CitaDto> Repetida(Cita cita, ReservarCitaComando c) =>
        (cita.IdLead, cita.Agencia, cita.FechaHora) == (c.IdLead, c.Agencia, c.FechaHora)
            ? CitaDto.De(cita)
            : Errores.CitaExistente;
}
