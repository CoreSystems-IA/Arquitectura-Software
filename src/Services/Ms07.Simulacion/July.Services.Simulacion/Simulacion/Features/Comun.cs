using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Simulaciones;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Models;

namespace July.Services.Simulaciones.Features;

internal static class Errores
{
    public static readonly Error NoEncontrada = Error.NoEncontrado(
        "MS07.SIMULACION_NO_ENCONTRADA",
        "La simulación no existe."
    );

    public static readonly Error Existente = Error.Conflicto(
        "MS07.SIMULACION_EXISTENTE",
        "Ese identificador ya está en uso."
    );

    public static readonly Error LineaNoVigente = Error.Conflicto(
        "MS07.LINEA_NO_VIGENTE",
        "La línea de crédito no está vigente."
    );

    public static readonly Error Cambio = Error.Conflicto(
        "MS07.SIMULACION_CAMBIO",
        "La simulación cambió mientras se guardaba; vuelva a intentarlo."
    );
}

internal static class Guardado
{
    /// <summary>Cuántas veces se relee si otra escritura se adelantó.</summary>
    public const int Intentos = 3;

    public static async Task<bool> GuardarNuevaAsync(
        this ISimulacionRepositorio simulaciones,
        Simulacion s,
        IEventPublisher publicador,
        CancellationToken cancelacion
    )
    {
        simulaciones.Agregar(s);
        await publicador
            .PublishAsync(
                new SimulacionCalculada(
                    s.IdSimulacion,
                    s.IdSolicitud,
                    s.LineaCodigo,
                    s.LineaVersion,
                    s.Monto,
                    s.Plazo,
                    s.CuotaMensual,
                    s.TotalPagar
                ),
                cancelacion
            )
            .ConfigureAwait(false);
        return await simulaciones.GuardarAsync(cancelacion).ConfigureAwait(false);
    }
}
