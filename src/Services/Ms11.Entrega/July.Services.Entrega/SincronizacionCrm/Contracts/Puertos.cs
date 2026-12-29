using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Entrega.Contracts;

/// <summary>Lo que el CRM guarda de un lead. Si no cambia, no se vuelve a enviar.</summary>
public sealed record LeadCrm(
    Guid IdLead,
    string? NumeroSeguimiento,
    string? Nombres,
    string? Cedula,
    string? Telefono,
    string? Correo,
    CondicionSocio? CondicionSocio,
    string? Linea,
    string? Necesidad,
    decimal? Monto,
    int? Plazo,
    string? Destino,
    ResultadoPrecalificacion? Resultado,
    Prioridad? Prioridad,
    EstadoLead? Estado,
    string? Agencia,
    DateTimeOffset? FechaCita,
    string? MotivoCierre,
    DateTimeOffset? CerradoEn
)
{
    /// <summary>Lleva el estado final de un lead cerrado (paso 53).</summary>
    public bool EsCierre => CerradoEn is not null && Estado is EstadoLead.Desembolsado or EstadoLead.Perdido;

    public static LeadCrm De(FichaLead f)
    {
        ArgumentNullException.ThrowIfNull(f);
        return new(
            f.IdLead,
            f.NumeroSeguimiento,
            f.Nombres,
            f.Cedula,
            f.Telefono,
            f.Correo,
            f.CondicionSocio,
            f.Linea,
            f.Necesidad,
            f.Monto,
            f.Plazo,
            f.Destino,
            f.Resultado,
            f.Prioridad,
            f.EstadoLead,
            f.Agencia,
            f.FechaCita,
            f.MotivoCierre,
            f.CerradoEn
        );
    }

    // Lleva la identidad: que no acabe en un registro por descuido.
    public override string ToString() => $"LeadCrm {IdLead}";
}

/// <summary>CLS-01 <c>CRMCooperativa</c>.</summary>
public interface ICrmCooperativa
{
    /// <summary><c>buscarLead()</c>: el idCRM de un registro previo, o <c>null</c>.</summary>
    Task<string?> BuscarLeadAsync(string? cedula, string? telefono, CancellationToken cancelacion);

    /// <summary><c>sincronizarLead()</c>: crea sin <paramref name="idCrm"/>, actualiza con él.</summary>
    Task<string> SincronizarLeadAsync(LeadCrm lead, string? idCrm, CancellationToken cancelacion);
}

/// <summary>El CRM no aceptó la llamada.</summary>
public sealed class CrmNoDisponibleException() : Exception("El CRM no respondió.");

/// <summary>Sección <c>Crm</c>.</summary>
public sealed class OpcionesCrm
{
    public const string Seccion = "Crm";

    public int MaxIntentos { get; set; } = 5;

    public TimeSpan EsperaInicial { get; set; } = TimeSpan.FromSeconds(30);
}

public interface ISincronizacionRepositorio
{
    Task<SincronizacionCrm?> ObtenerAsync(Guid idLead, CancellationToken cancelacion);

    Task<IReadOnlyList<Guid>> PendientesAsync(DateTimeOffset ahora, int maximo, CancellationToken cancelacion);

    /// <summary>Las que cambiaron hace menos, primero.</summary>
    Task<IReadOnlyList<SincronizacionCrm>> ListarAsync(
        EstadoSincronizacion? estado,
        int maximo,
        CancellationToken cancelacion
    );

    /// <summary>Si ese idCRM ya es de otro lead.</summary>
    Task<bool> EsDeOtroAsync(string idCrm, Guid idLead, CancellationToken cancelacion);

    void Agregar(SincronizacionCrm entrega);

    /// <summary>Suelta lo leído, para volver a leer lo que haya ahora.</summary>
    void Olvidar();

    /// <summary>Como <see cref="IFichaRepositorio.GuardarAsync"/>.</summary>
    Task<bool> GuardarAsync(CancellationToken cancelacion);
}
