using July.Services.Auditoria.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Auditoria.Dtos.V1;

public sealed record EventoDto(
    long Secuencia,
    DateTimeOffset OcurridoEn,
    string Entidad,
    Guid IdEntidad,
    string Atributo,
    string? ValorAnterior,
    string? ValorNuevo,
    string Metodo,
    string? Paso,
    string? Capacidad,
    string Agente,
    Guid? IdColaborador,
    Guid? IdMensajeOrigen,
    string Hash
)
{
    public static EventoDto De(EventoBitacora e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new(
            e.Secuencia,
            e.OcurridoEn,
            e.Entidad,
            e.IdEntidad,
            e.Atributo,
            e.ValorAnterior,
            e.ValorNuevo,
            e.Metodo,
            e.Paso,
            e.Capacidad,
            ValorCls.De(e.Agente),
            e.IdColaborador,
            e.IdMensajeOrigen,
            Convert.ToHexStringLower(e.Hash)
        );
    }
}

/// <summary><c>Siguiente</c> es el <c>despuesDe</c> de la página que sigue; <c>null</c> si no hay más.</summary>
public sealed record PaginaBitacoraDto(IReadOnlyList<EventoDto> Eventos, long? Siguiente);

public sealed record VerificacionDto(bool Integra, long Verificados, long? Secuencia, string? Problema);

public sealed record EmbudoDto(
    int Conversaciones,
    int LeadsRegistrados,
    int SolicitudesConfirmadas,
    int Precalificados,
    int ConCita,
    int Asignados,
    int EnGestion,
    int Desembolsados,
    int Perdidos
);
