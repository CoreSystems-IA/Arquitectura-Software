using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Models;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Notificaciones.Features.EntregarAviso.V1;

/// <summary>Devuelve <c>true</c> si el aviso salió y quedó anotado.</summary>
public sealed record EntregarAvisoComando(Guid IdAviso) : ICommand<bool>;

/// <summary>Primero reclama el aviso, así dos réplicas no lo envían dos veces.</summary>
public sealed partial class EntregarAvisoManejador(
    IAvisoRepositorio avisos,
    IServicioNotificaciones servicio,
    IEventPublisher publicador,
    TimeProvider reloj,
    IOptions<OpcionesNotificaciones> opciones,
    ILogger<EntregarAvisoManejador> registro
) : ICommandHandler<EntregarAvisoComando, bool>
{
    public static readonly TimeSpan Vuelo = TimeSpan.FromMinutes(2);

    public async Task<Result<bool>> HandleAsync(EntregarAvisoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var aviso = await avisos.ObtenerAsync(comando.IdAviso, cancelacion).ConfigureAwait(false);
        var ahora = reloj.GetUtcNow();
        if (aviso is null || !aviso.Toca(ahora))
        {
            return false;
        }

        aviso.Reclamar(ahora + Vuelo);
        if (!await avisos.GuardarAsync(cancelacion).ConfigureAwait(false))
        {
            return false;
        }

        EnvioAviso envio;
        try
        {
            await servicio
                .EnviarAsync(
                    new(aviso.Id, aviso.RolDestino, aviso.IdColaborador, aviso.Agencia, aviso.Contenido),
                    cancelacion
                )
                .ConfigureAwait(false);
            envio = aviso.Enviado(reloj.GetUtcNow());
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // Solo códigos y tipos: el mensaje de la excepción puede repetir el contenido.
            var motivo =
                ex is ServicioNotificacionesNoDisponibleException ? "SERVICIO_NO_DISPONIBLE" : "ERROR_DEL_SERVICIO";
            SinEnviar(registro, aviso.Id, ex.GetType().Name);
            envio = aviso.Fallar(motivo, opciones.Value.MaxIntentos, opciones.Value.EsperaInicial, reloj.GetUtcNow());
        }

        avisos.Agregar(envio);
        await PublicarAsync(aviso, envio.Fecha, cancelacion).ConfigureAwait(false);
        // Si no se guarda, al vencer la reclamación se reenvía con el mismo identificador.
        return await avisos.GuardarAsync(cancelacion).ConfigureAwait(false) && aviso.Estado == EstadoAviso.Enviado;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "El aviso {IdAviso} no salió ({Tipo}).")]
    private static partial void SinEnviar(ILogger registro, Guid idAviso, string tipo);

    private async Task PublicarAsync(Aviso a, DateTimeOffset ahora, CancellationToken cancelacion)
    {
        IntegrationEvent? evento = a.Estado switch
        {
            EstadoAviso.Enviado => new NotificacionEnviada(a.Id, a.RolDestino, a.IdColaborador, a.Agencia, a.Intentos)
            {
                OcurridoEn = ahora,
            },
            EstadoAviso.Fallido => new NotificacionFallida(a.Id, a.RolDestino, a.IdColaborador, a.Agencia, a.Intentos)
            {
                OcurridoEn = ahora,
            },
            _ => null,
        };
        if (evento is not null)
        {
            await publicador.PublishAsync(evento, cancelacion).ConfigureAwait(false);
        }
    }
}
