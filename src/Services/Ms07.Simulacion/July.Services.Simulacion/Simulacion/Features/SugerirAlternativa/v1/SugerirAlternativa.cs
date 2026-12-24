using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Dtos.V1;
using July.Services.Simulaciones.Models;

namespace July.Services.Simulaciones.Features.SugerirAlternativa.V1;

public sealed record SugerirAlternativaPeticion(Guid? IdSimulacion, decimal? CapacidadPago);

public sealed record SugerirAlternativaComando(Guid IdBase, Guid IdSimulacion, decimal CapacidadPago)
    : ICommand<AlternativaDto>;

public sealed class SugerirAlternativaValidador : AbstractValidator<SugerirAlternativaPeticion>
{
    public SugerirAlternativaValidador()
    {
        RuleFor(p => p.IdSimulacion).Must(id => id is { } v && v != Guid.Empty).WithMessage("Es obligatorio.");
        RuleFor(p => p.CapacidadPago).Must(c => c is > 0).WithMessage("Es un valor positivo.");
    }
}

/// <summary>CU-08 flujo 2, paso 72l.</summary>
public sealed class SugerirAlternativaManejador(
    ISimulacionRepositorio simulaciones,
    ICatalogoLineas lineas,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<SugerirAlternativaComando, AlternativaDto>
{
    public async Task<Result<AlternativaDto>> HandleAsync(
        SugerirAlternativaComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var origen = await simulaciones.ObtenerAsync(comando.IdBase, cancelacion).ConfigureAwait(false);
            if (origen is null)
            {
                return Errores.NoEncontrada;
            }

            if (await simulaciones.ObtenerAsync(comando.IdSimulacion, cancelacion).ConfigureAwait(false) is { } misma)
            {
                var suya =
                    misma.IdSimulacion != origen.IdSimulacion
                    && misma.IdSolicitud == origen.IdSolicitud
                    && misma.Origen == OrigenSimulacion.Sugerida
                    && misma.CuotaMensual <= comando.CapacidadPago;
                return suya ? new AlternativaDto(SimulacionDto.De(misma)) : Errores.Existente;
            }

            var linea = await lineas.ObtenerAsync(origen.LineaCodigo, cancelacion).ConfigureAwait(false);
            if (linea is null)
            {
                return Errores.LineaNoVigente;
            }

            var nueva = origen.SugerirAlternativa(
                comando.CapacidadPago,
                linea,
                comando.IdSimulacion,
                reloj.GetUtcNow()
            );
            if (nueva is null)
            {
                return new AlternativaDto(null);
            }

            if (await simulaciones.GuardarNuevaAsync(nueva, publicador, cancelacion).ConfigureAwait(false))
            {
                return new AlternativaDto(SimulacionDto.De(nueva));
            }
        }

        return Errores.Cambio;
    }
}
