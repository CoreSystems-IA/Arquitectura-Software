using System.Collections.Concurrent;
using July.Services.Notificaciones.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace July.Services.Notificaciones.Shared.Clients;

/// <summary>Sección <c>Notificaciones:Simulado</c>.</summary>
public sealed class OpcionesNotificacionesSimuladas
{
    public const string Seccion = "Notificaciones:Simulado";

    /// <summary>Cuántas de las primeras llamadas fallan.</summary>
    public int FallosIniciales { get; set; }

    public bool FallarSiempre { get; set; }
}

/// <summary>Servicio en memoria. En producción rechaza todo: no hay todavía adaptador real.</summary>
public sealed class NotificacionesSimuladas(
    IOptions<OpcionesNotificacionesSimuladas> opciones,
    IHostEnvironment entorno
) : IServicioNotificaciones
{
    private int _llamadas;

    public ConcurrentDictionary<Guid, AvisoSaliente> Enviados { get; } = new();

    public Task EnviarAsync(AvisoSaliente aviso, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(aviso);
        if (
            entorno.IsProduction()
            || opciones.Value.FallarSiempre
            || Interlocked.Increment(ref _llamadas) <= opciones.Value.FallosIniciales
        )
        {
            throw new ServicioNotificacionesNoDisponibleException();
        }

        Enviados[aviso.IdAviso] = aviso;
        return Task.CompletedTask;
    }
}
