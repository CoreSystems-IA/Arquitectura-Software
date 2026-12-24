using July.BuildingBlocks.Core.Messaging;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Prospectos.TestShared;

public sealed class RepositorioEnMemoria : IProspectoRepositorio
{
    public List<Prospecto> Prospectos { get; } = [];

    public int Guardados { get; private set; }

    public Task<Prospecto?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion) =>
        Task.FromResult(Prospectos.Find(p => p.IdProspecto == idProspecto));

    public Task<Prospecto?> BuscarPorTelefonoWhatsappAsync(string telefono, CancellationToken cancelacion) =>
        Task.FromResult(Prospectos.Find(p => p.Canal == TipoCanal.Whatsapp && p.Telefono == telefono));

    /// <summary>El próximo alta pierde la carrera: otra petición guardó antes este prospecto.</summary>
    public Prospecto? Ganador { get; set; }

    public void Agregar(Prospecto prospecto) => Prospectos.Add(prospecto);

    public Task<bool> CrearAsync(Prospecto prospecto, CancellationToken cancelacion)
    {
        if (Ganador is not null)
        {
            Prospectos.Add(Ganador);
            return Task.FromResult(false);
        }

        Prospectos.Add(prospecto);
        Guardados++;
        return Task.FromResult(true);
    }

    public Task GuardarAsync(CancellationToken cancelacion)
    {
        Guardados++;
        return Task.CompletedTask;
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

/// <summary>Core programable: responde, falla o tarda.</summary>
public sealed class CoreFalso : ISistemaCore
{
    public bool CedulaValida { get; set; } = true;

    public CondicionSocio Condicion { get; set; } = CondicionSocio.NoSocio;

    public DateOnly? FechaIngreso { get; set; }

    public bool Falla { get; set; }

    /// <summary>No responde nunca e ignora la cancelación, como un adaptador mal hecho.</summary>
    public bool Colgado { get; set; }

    public int Llamadas { get; private set; }

    public async Task<bool> ValidarCedulaAsync(string cedula, CancellationToken cancelacion)
    {
        await ResponderAsync();
        return CedulaValida;
    }

    public async Task<CondicionSocio> ConsultarSocioAsync(Prospecto prospecto, CancellationToken cancelacion)
    {
        await ResponderAsync();
        prospecto.CompletarDesdeCore(Condicion, FechaIngreso);
        return Condicion;
    }

    private Task ResponderAsync()
    {
        Llamadas++;
        if (Falla)
        {
            throw new HttpRequestException("Core caído.");
        }

        return Colgado ? new TaskCompletionSource().Task : Task.CompletedTask;
    }
}
