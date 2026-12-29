using July.Services.Asignacion.Models;

namespace July.Services.Asignacion.Contracts;

public interface IAsignacionRepositorio
{
    Task<Models.Asignacion?> ObtenerAsync(Guid idLead, CancellationToken cancelacion);

    /// <summary>Los leads a los que les toca: por asignar, por reintentar o con el plazo vencido.</summary>
    Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion);

    /// <summary>Los leads con una reactivación pendiente.</summary>
    Task<IReadOnlyList<Guid>> PorReactivarAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion);

    /// <summary>Lo más nuevo primero. <c>null</c> no filtra.</summary>
    Task<IReadOnlyList<Models.Asignacion>> ListarAsync(
        EstadoAsignacion? estado,
        Guid? idAsesor,
        int maximo,
        CancellationToken cancelacion
    );

    /// <summary>Las de esos leads; <c>idAsesor</c> limita a los suyos.</summary>
    Task<IReadOnlyList<Models.Asignacion>> DeLeadsAsync(
        IReadOnlyCollection<Guid> leads,
        Guid? idAsesor,
        CancellationToken cancelacion
    );

    /// <summary>CLS-01 <c>/cargaActual</c>: leads ASIGNADO o EN_GESTION de cada asesor.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CargasAsync(IReadOnlyCollection<Guid> asesores, CancellationToken cancelacion);

    void Agregar(Models.Asignacion asignacion);

    /// <summary>Descarta lo leído, para releer tras un choque.</summary>
    void Olvidar();

    /// <summary>
    /// Guarda la asignación, el asesor y los eventos en una transacción. <c>false</c> si otro escribió antes.
    /// </summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}

/// <summary>MS-11. <c>null</c> si no respondió o no hay criterios vigentes.</summary>
public interface ICriteriosPrioridad
{
    Task<int?> MaxReactivacionesAsync(CancellationToken cancelacion);
}
