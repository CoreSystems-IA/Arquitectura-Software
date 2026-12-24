using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Canales.Contracts;
using July.Services.Canales.Models;
using July.Services.Shared.Canales;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Features.PublicarEntrantes.V1;

/// <summary>Devuelve cuántas entradas salieron de la cola.</summary>
public sealed record PublicarEntrantesComando : ICommand<int>;

/// <summary>Limita la salida de la cola a la capacidad por minuto, en ventanas fijas.</summary>
// shortcut: el cupo es por proceso; con varias réplicas hay que repartirlo o llevarlo a Redis.
public sealed class CupoPorMinuto(TimeProvider reloj, IOptions<OpcionesCanales> opciones)
{
    private DateTimeOffset _inicio;
    private int _usados;

    public int Disponible()
    {
        var ahora = reloj.GetUtcNow();
        if (ahora - _inicio >= TimeSpan.FromMinutes(1))
        {
            _inicio = ahora;
            _usados = 0;
        }

        return Math.Max(0, opciones.Value.CapacidadPorMinuto - _usados);
    }

    public void Consumir(int cantidad) => _usados += cantidad;
}

/// <summary>CU-08 flujo 1, pasos 5 a 7 y 7b.</summary>
public sealed partial class PublicarEntrantesManejador(
    IColaEntrada cola,
    ICampanas campanas,
    IRegistroEntrantes registroEntrantes,
    IEventPublisher publicador,
    CupoPorMinuto cupo,
    IOptions<OpcionesCanales> opciones,
    TimeProvider reloj,
    ILogger<PublicarEntrantesManejador> registro
) : ICommandHandler<PublicarEntrantesComando, int>
{
    // Ecuador continental no cambia de hora.
    private static readonly TimeSpan Ecuador = TimeSpan.FromHours(-5);

    public async Task<Result<int>> HandleAsync(PublicarEntrantesComando comando, CancellationToken cancelacion)
    {
        var maximo = Math.Min(cupo.Disponible(), opciones.Value.TamanoLote);
        if (maximo == 0)
        {
            return 0;
        }

        var entradas = await cola.LeerAsync(maximo, cancelacion).ConfigureAwait(false);
        if (entradas.Count == 0)
        {
            return 0;
        }

        foreach (var (id, mensaje) in entradas)
        {
            if (mensaje is null)
            {
                // Se confirma y se descarta: dejarla pendiente bloquearía la cola.
                Ilegible(registro, id);
            }
            else if (!await registroEntrantes.YaRegistradoAsync(mensaje.IdMensaje, cancelacion).ConfigureAwait(false))
            {
                await PublicarAsync(mensaje, cancelacion).ConfigureAwait(false);
            }
        }

        await registroEntrantes.GuardarAsync(cancelacion).ConfigureAwait(false);
        // Solo después de guardar: si cae en medio, se vuelve a leer y el outbox ya lo tiene.
        await cola.ConfirmarAsync([.. entradas.Select(e => e.Id)], cancelacion).ConfigureAwait(false);
        cupo.Consumir(entradas.Count);
        return entradas.Count;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "La entrada {Entrada} de la cola es ilegible y se descarta.")]
    private static partial void Ilegible(ILogger registro, string entrada);

    private async Task PublicarAsync(MensajeEnCola mensaje, CancellationToken cancelacion)
    {
        string? codigo = null;
        if (mensaje.CampanaEtiqueta is { Length: <= Campana.LargoCodigo } etiqueta)
        {
            var hoy = DateOnly.FromDateTime(reloj.GetUtcNow().ToOffset(Ecuador).DateTime);
            codigo = (await campanas.BuscarVigenteAsync(etiqueta, hoy, cancelacion).ConfigureAwait(false))?.Codigo;
        }

        await publicador
            .PublishAsync(
                new MensajeRecibido(
                    mensaje.IdMensaje,
                    mensaje.IdExterno,
                    mensaje.Canal,
                    mensaje.TelefonoCifrado,
                    mensaje.HuellaSesion,
                    mensaje.Tipo,
                    mensaje.Contenido,
                    mensaje.Opciones,
                    mensaje.Adjuntos,
                    mensaje.FechaHora,
                    mensaje.CampanaEtiqueta,
                    codigo
                )
                {
                    Id = mensaje.IdMensaje,
                },
                cancelacion
            )
            .ConfigureAwait(false);
    }
}
