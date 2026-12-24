using System.Text.RegularExpressions;
using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Dtos.V1;
using July.Services.Simulaciones.Models;

namespace July.Services.Simulaciones.Features.CalcularSimulacion.V1;

/// <summary>El identificador lo elige quien llama: reintentar no duplica.</summary>
public sealed record CalcularSimulacionComando(
    Guid? IdSimulacion,
    Guid? IdSolicitud,
    string? Linea,
    decimal? Monto,
    int? Plazo
) : ICommand<SimulacionDto>;

/// <summary>Forma de los datos; el rango lo decide MS-08.</summary>
public sealed partial class CalcularSimulacionValidador : AbstractValidator<CalcularSimulacionComando>
{
    private const string Obligatorio = "Es obligatorio.";

    public CalcularSimulacionValidador()
    {
        RuleFor(c => c.IdSimulacion).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(c => c.IdSolicitud).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(c => c.Linea).Must(l => l is not null && Forma().IsMatch(l)).WithMessage("No es un código de línea.");

        // Con más decimales la base redondearía y el total dejaría de cuadrar.
        RuleFor(c => c.Monto)
            .Must(m => m is > 0 && decimal.Round(m.Value, 2) == m)
            .WithMessage("Es un valor positivo con hasta dos decimales.");
        RuleFor(c => c.Plazo).Must(p => p is > 0 and <= short.MaxValue).WithMessage("Son meses, mayor que cero.");
    }

    [GeneratedRegex(@"^[A-Z0-9_]{1,20}\z")]
    private static partial Regex Forma();
}

/// <summary>CU-08 flujo 2, pasos 38, 39, 46 y 47, y A6.</summary>
public sealed class CalcularSimulacionManejador(
    ISimulacionRepositorio simulaciones,
    ICatalogoLineas lineas,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<CalcularSimulacionComando, SimulacionDto>
{
    public async Task<Result<SimulacionDto>> HandleAsync(
        CalcularSimulacionComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var (id, solicitud) = (comando.IdSimulacion!.Value, comando.IdSolicitud!.Value);
        var (codigo, monto, plazo) = (comando.Linea!, comando.Monto!.Value, comando.Plazo!.Value);
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            // La repetida devuelve lo guardado aunque la tasa haya cambiado.
            if (await simulaciones.ObtenerAsync(id, cancelacion).ConfigureAwait(false) is { } misma)
            {
                var igual =
                    (misma.IdSolicitud, misma.LineaCodigo, misma.Monto, misma.Plazo)
                    == (solicitud, codigo, monto, plazo);
                return igual ? SimulacionDto.De(misma) : Errores.Existente;
            }

            var condiciones = await lineas.CondicionesAsync(codigo, monto, plazo, cancelacion).ConfigureAwait(false);
            if (condiciones is null)
            {
                return Errores.LineaNoVigente;
            }

            if (condiciones.Motivo is { } motivo)
            {
                return Error.Conflicto("MS07.FUERA_DE_RANGO", motivo);
            }

            // shortcut: dos primeras simultáneas quedan las dos SOLICITADA; índice único si el origen llega a decidir algo.
            var previas = await simulaciones.DeSolicitudAsync(solicitud, cancelacion).ConfigureAwait(false);
            var nueva = Models.Simulacion.Calcular(
                id,
                solicitud,
                condiciones.Linea,
                monto,
                plazo,
                previas.Count == 0 ? OrigenSimulacion.Solicitada : OrigenSimulacion.Comparada,
                reloj.GetUtcNow()
            );
            if (await simulaciones.GuardarNuevaAsync(nueva, publicador, cancelacion).ConfigureAwait(false))
            {
                return SimulacionDto.De(nueva);
            }
        }

        return Errores.Cambio;
    }
}
