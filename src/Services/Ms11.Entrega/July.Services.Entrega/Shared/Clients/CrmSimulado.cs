using System.Collections.Concurrent;
using July.Services.Entrega.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace July.Services.Entrega.Shared.Clients;

/// <summary>Sección <c>Crm:Simulado</c>.</summary>
public sealed class OpcionesCrmSimulado
{
    public const string Seccion = "Crm:Simulado";

    /// <summary>Cuántas de las primeras llamadas fallan.</summary>
    public int FallosIniciales { get; set; }

    public bool FallarSiempre { get; set; }
}

/// <summary>CRM en memoria. En producción rechaza todo: no hay todavía adaptador real.</summary>
public sealed class CrmSimulado(IOptions<OpcionesCrmSimulado> opciones, IHostEnvironment entorno) : ICrmCooperativa
{
    private int _llamadas;

    public ConcurrentDictionary<string, LeadCrm> Registros { get; } = new();

    public Task<string?> BuscarLeadAsync(string? cedula, string? telefono, CancellationToken cancelacion)
    {
        Comprobar();
        var previo = Registros.FirstOrDefault(r =>
            (cedula is not null && r.Value.Cedula == cedula) || (telefono is not null && r.Value.Telefono == telefono)
        );
        return Task.FromResult<string?>(previo.Key);
    }

    public Task<string> SincronizarLeadAsync(LeadCrm lead, string? idCrm, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(lead);
        Comprobar();
        var id = idCrm ?? $"CRM-{Guid.NewGuid():N}";
        Registros[id] = lead;
        return Task.FromResult(id);
    }

    private void Comprobar()
    {
        if (
            entorno.IsProduction()
            || opciones.Value.FallarSiempre
            || Interlocked.Increment(ref _llamadas) <= opciones.Value.FallosIniciales
        )
        {
            throw new CrmNoDisponibleException();
        }
    }
}
