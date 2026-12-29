using July.Services.Shared.Enumeraciones;

namespace July.Services.Auditoria.Models;

/// <summary><c>tipo_agente</c> de DAT-02 (brecha B-03; falta en CLS-01).</summary>
public enum TipoAgente
{
    [ValorCls("PROSPECTO")]
    Prospecto,

    [ValorCls("JULY")]
    July,

    [ValorCls("COLABORADOR")]
    Colaborador,

    [ValorCls("CANAL")]
    Canal,

    [ValorCls("SISTEMA_CORE")]
    SistemaCore,

    [ValorCls("CRM")]
    Crm,

    [ValorCls("TEMPORIZADOR")]
    Temporizador,
}
