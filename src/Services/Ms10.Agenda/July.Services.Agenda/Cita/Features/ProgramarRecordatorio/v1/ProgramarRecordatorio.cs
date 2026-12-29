using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;

namespace July.Services.Agenda.Features.ProgramarRecordatorio.V1;

public sealed record ProgramarRecordatorioPeticion(string? Fecha);

public sealed record ProgramarRecordatorioComando(Guid IdCita, DateTimeOffset Fecha, Guid IdAsesor) : ICommand<CitaDto>;

public sealed class ProgramarRecordatorioValidador : AbstractValidator<ProgramarRecordatorioPeticion>
{
    public ProgramarRecordatorioValidador() =>
        RuleFor(p => p.Fecha).Must(t => FechaConZona.Leer(t, out _)).WithMessage("Fecha y hora con zona.");
}

/// <summary>CU-08 flujo 3, pasos 25 a 27.</summary>
public sealed class ProgramarRecordatorioManejador(ICitaRepositorio citas, TimeProvider reloj)
    : ICommandHandler<ProgramarRecordatorioComando, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ProgramarRecordatorioComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var cita = await citas.ObtenerAsync(comando.IdCita, cancelacion).ConfigureAwait(false);
            if (cita is null)
            {
                return Errores.CitaNoEncontrada;
            }

            var asesor = await citas.AsesorDeAsync(cita.IdLead, cancelacion).ConfigureAwait(false);
            if (asesor?.IdAsesor != comando.IdAsesor)
            {
                return Errores.NoEsSuAsesor;
            }

            if (asesor.CerradoEn is not null)
            {
                return Errores.RecordatorioNoValido;
            }

            if (!cita.ProgramarRecordatorio(comando.Fecha, reloj.GetUtcNow()))
            {
                return Errores.RecordatorioNoValido;
            }

            if (await citas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return CitaDto.De(cita);
            }
        }

        return Errores.Cambio;
    }
}
