using System.Text.Json.Serialization;

namespace July.Services.Shared.Enumeraciones;

/// <summary>De dónde salió un dato de identidad (DAT-02 <c>origen_dato</c>, brecha B-01; falta en CLS-01).</summary>
[JsonConverter(typeof(ValorClsJson))]
public enum OrigenDato
{
    [ValorCls("DECLARADO")]
    Declarado,

    [ValorCls("CORE")]
    Core,

    [ValorCls("VERIFICADO_AGENCIA")]
    VerificadoAgencia,
}
