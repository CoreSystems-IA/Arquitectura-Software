using July.BuildingBlocks.Core.Messaging;
using July.Services.Leads.Contracts;
using July.Services.Leads.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.TestShared;

public static class Datos
{
    public const string Linea = "MICRO";
    public const string Necesidad = "Capital para mi tienda";

    public static Lead Lead(Guid? prospecto = null, Guid? conversacion = null) =>
        Models.Lead.Registrar(prospecto ?? Guid.NewGuid(), conversacion ?? Guid.NewGuid(), Linea, Necesidad);

    /// <summary>Estados que en esta historia nadie alcanza por el dominio (ASIGNADO en adelante).</summary>
    public static Lead EnEstado(EstadoLead estado)
    {
        var lead = Lead();
        typeof(Lead).GetProperty(nameof(Models.Lead.Estado))!.SetValue(lead, estado);
        return lead;
    }
}

public sealed class PublicadorEnMemoria : IEventPublisher
{
    public List<IntegrationEvent> Eventos { get; } = [];

    public Task PublishAsync(IntegrationEvent evento, CancellationToken cancelacion)
    {
        Eventos.Add(evento);
        return Task.CompletedTask;
    }
}

public sealed class RepositorioEnMemoria(PublicadorEnMemoria publicador) : ILeadRepositorio
{
    private Lead? _pendiente;

    public List<Lead> Leads { get; } = [];

    /// <summary>Cada elemento hace fallar un guardado; antes hace lo que habría hecho la otra petición.</summary>
    public Queue<Action<Lead>> Choques { get; } = new();

    public List<string> NumerosRechazados { get; } = [];

    public int Guardados { get; private set; }

    private Action? _deshacer;

    public Task<Lead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion)
    {
        var lead = Leads.Find(l => l.IdLead == idLead);
        if (lead is not null)
        {
            var (estado, linea) = (lead.Estado, lead.LineaCodigo);
            _deshacer = () =>
            {
                typeof(Lead).GetProperty(nameof(Lead.Estado))!.SetValue(lead, estado);
                typeof(Lead).GetProperty(nameof(Lead.LineaCodigo))!.SetValue(lead, linea);
            };
        }

        return Task.FromResult(lead);
    }

    public Task<Lead?> BuscarPorConversacionAsync(Guid idConversacion, CancellationToken cancelacion) =>
        Task.FromResult(Leads.Find(l => l.IdConversacion == idConversacion));

    public Task<IReadOnlyList<Lead>> ListarAsync(
        EstadoLead? estado,
        Guid? idAsesor,
        Guid? despuesDe,
        int maximo,
        CancellationToken cancelacion
    ) =>
        Task.FromResult<IReadOnlyList<Lead>>(
            Leads
                .Where(l => estado is null || l.Estado == estado)
                .Where(l => idAsesor is null || l.IdAsesor == idAsesor)
                .OrderByDescending(l => l.FechaRegistro)
                .ThenByDescending(l => l.IdLead)
                .SkipWhile(l => despuesDe is not null && l.IdLead != despuesDe)
                .Skip(despuesDe is null ? 0 : 1)
                .Take(maximo)
                .ToList()
        );

    public void Agregar(Lead lead) => _pendiente = lead;

    /// <summary>El próximo cambio de un lead ya guardado pierde contra otra petición.</summary>
    public int CambiosQueChocan { get; set; }

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        if (_pendiente is not { } lead)
        {
            if (CambiosQueChocan > 0)
            {
                CambiosQueChocan--;
                // Como la base: la relectura no trae el cambio que perdió.
                _deshacer?.Invoke();
                return Task.FromResult(false);
            }

            Guardados++;
            return Task.FromResult(true);
        }

        _pendiente = null;
        if (Choques.TryDequeue(out var choque))
        {
            // Como la transacción real: ni el lead ni su evento quedan.
            publicador.Eventos.RemoveAt(publicador.Eventos.Count - 1);
            NumerosRechazados.Add(lead.NumeroSeguimiento);
            choque(lead);
            return Task.FromResult(false);
        }

        Leads.Add(lead);
        Guardados++;
        return Task.FromResult(true);
    }
}

/// <summary>MICRO y CONSUMO están vigentes.</summary>
public sealed class CatalogoFalso : ICatalogoLineas
{
    public Exception? Falla { get; set; }

    public Task<bool> VigenteAsync(string codigo, CancellationToken cancelacion) =>
        Falla is null ? Task.FromResult(codigo is "MICRO" or "CONSUMO") : Task.FromException<bool>(Falla);
}
