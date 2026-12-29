using July.Services.Auditoria.Models;

namespace July.Services.Auditoria.Contracts;

public sealed record FiltroBitacora(
    string? Entidad,
    Guid? IdEntidad,
    DateTimeOffset? Desde,
    DateTimeOffset? Hasta,
    long DespuesDe
);

public interface IBitacoraRepositorio
{
    /// <summary>Se encadenan y guardan con el próximo guardado de la unidad de trabajo.</summary>
    void Agregar(IEnumerable<EventoBitacora> eventos, IEnumerable<Vinculo> vinculos);

    /// <summary>Por secuencia, a partir de la siguiente a <c>DespuesDe</c>.</summary>
    Task<IReadOnlyList<EventoBitacora>> ListarAsync(FiltroBitacora filtro, int maximo, CancellationToken cancelacion);

    Task<IReadOnlyList<Vinculo>> HijosAsync(
        string entidadPadre,
        IReadOnlyList<Guid> idsPadre,
        CancellationToken cancelacion
    );

    /// <summary>Todo lo de esos identificadores, en orden de ocurrencia.</summary>
    Task<IReadOnlyList<EventoBitacora>> DeAsync(IReadOnlyList<Guid> ids, CancellationToken cancelacion);

    /// <summary>Entidades distintas con ese atributo en el rango; con <paramref name="valores"/>, solo esos.</summary>
    Task<int> ContarAsync(
        string entidad,
        string atributo,
        IReadOnlyList<string>? valores,
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        CancellationToken cancelacion
    );

    /// <summary>Leads distintos con una cita anotada en el rango.</summary>
    Task<int> ContarLeadsConCitaAsync(DateTimeOffset? desde, DateTimeOffset? hasta, CancellationToken cancelacion);
}
