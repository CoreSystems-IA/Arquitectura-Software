using System.Text.Json.Serialization;

namespace July.Services.Shared.Enumeraciones;

/// <summary>Lo que MS-03 entiende de un mensaje (CU-08 flujo 1; falta en CLS-01).</summary>
[JsonConverter(typeof(ValorClsJson))]
public enum Intencion
{
    [ValorCls("DESCONOCIDA")]
    Desconocida,

    [ValorCls("CREDITO")]
    Credito,

    [ValorCls("PREGUNTA_FRECUENTE")]
    PreguntaFrecuente,

    [ValorCls("HABLAR_CON_ASESOR")]
    HablarConAsesor,

    [ValorCls("RETIRAR_CONSENTIMIENTO")]
    RetirarConsentimiento,
}
