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

    public Task<Lead?> ObtenerAsync(Guid idLead, CancellationToken cancelacion) =>
        Task.FromResult(Leads.Find(l => l.IdLead == idLead));

    public Task<Lead?> BuscarPorConversacionAsync(Guid idConversacion, CancellationToken cancelacion) =>
        Task.FromResult(Leads.Find(l => l.IdConversacion == idConversacion));

    public void Agregar(Lead lead) => _pendiente = lead;

    public Task<bool> GuardarAsync(CancellationToken cancelacion)
    {
        var lead = _pendiente!;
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
