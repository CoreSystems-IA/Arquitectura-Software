using July.BuildingBlocks.Core.Messaging;

namespace July.Services.Shared.Simulaciones;

/// <summary>Se calculó un escenario (src/Contracts/asyncapi/ms07-simulacion).</summary>
public sealed record SimulacionCalculada(
    Guid IdSimulacion,
    Guid IdSolicitud,
    string Linea,
    string VersionLinea,
    decimal Monto,
    int Plazo,
    decimal CuotaMensual,
    decimal TotalPagar
) : IntegrationEvent
{
    public override string ClaveEnrutamiento => "ms07.simulacion-calculada";
}
