using System.Text.Json.Serialization;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Simulaciones.Models;

/// <summary><c>origen_simulacion</c> de DAT-02; solo lo usa MS-07.</summary>
[JsonConverter(typeof(ValorClsJson))]
public enum OrigenSimulacion
{
    [ValorCls("SOLICITADA")]
    Solicitada,

    [ValorCls("COMPARADA")]
    Comparada,

    [ValorCls("SUGERIDA")]
    Sugerida,
}
