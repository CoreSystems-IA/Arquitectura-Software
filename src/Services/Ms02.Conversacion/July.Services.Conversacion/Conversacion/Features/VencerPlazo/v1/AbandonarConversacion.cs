using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Logging;

namespace July.Services.Conversaciones.Features.VencerPlazo.V1;

/// <summary>Devuelve <c>false</c> si ya no estaba vencida o ganó otra petición.</summary>
public sealed record AbandonarConversacionComando(Guid IdConversacion, DateTimeOffset Limite) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 2, pasos 25e a 30e. El estado, el evento y el mensaje se guardan juntos: con la concurrencia de
/// <c>conversacion</c>, entre dos réplicas o contra un mensaje del prospecto solo gana uno.
/// </summary>
public sealed partial class AbandonarConversacionManejador(
    IConversacionRepositorio conversaciones,
    IPlantillaRepositorio plantillas,
    IParametroRepositorio parametros,
    IProspectos prospectos,
    Salida salida,
    IEventPublisher publicador,
    ILogger<AbandonarConversacionManejador> registro
) : ICommandHandler<AbandonarConversacionComando, bool>
{
    public async Task<Result<bool>> HandleAsync(AbandonarConversacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var c = await conversaciones.ObtenerAsync(comando.IdConversacion, cancelacion).ConfigureAwait(false);
        if (c is null || !c.Vencida(comando.Limite))
        {
            return false;
        }

        c.MarcarAbandonada();
        await publicador
            .PublishAsync(
                new ConversacionAbandonada(c.IdConversacion, c.IdProspecto, c.Canal, c.UltimoPaso),
                cancelacion
            )
            .ConfigureAwait(false);
        await EnviarRetomaAsync(c, cancelacion).ConfigureAwait(false);
        return await conversaciones.GuardarAsync(cancelacion).ConfigureAwait(false);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Sin plantilla de retoma publicada: {IdConversacion} queda abandonada sin mensaje."
    )]
    private static partial void SinPlantilla(ILogger registro, Guid idConversacion);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Sin valor vigente para {Clave}: {IdConversacion} queda abandonada sin mensaje."
    )]
    private static partial void SinValor(ILogger registro, string clave, Guid idConversacion);

    /// <summary>Pasos 27e a 30e. Sin plantilla, o sin un valor que pide, no se envía nada.</summary>
    private async Task EnviarRetomaAsync(Conversacion c, CancellationToken cancelacion)
    {
        var plantilla = await plantillas.VigenteAsync(TipoPlantilla.Retoma, cancelacion).ConfigureAwait(false);
        if (plantilla is null)
        {
            SinPlantilla(registro, c.IdConversacion);
            return;
        }

        var variables = PlantillaMensaje.VariablesDe(plantilla.Texto);
        var datos = (await parametros.VigentesAsync(cancelacion).ConfigureAwait(false)).ToDictionary(
            p => p.Clave,
            p => p.Valor
        );
        if (variables.Contains("nombre"))
        {
            var prospecto = await prospectos.ObtenerAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
            datos["nombre"] = prospecto.Nombres?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
                ?? "de nuevo";
        }

        if (variables.FirstOrDefault(v => !datos.ContainsKey(v)) is { } falta)
        {
            SinValor(registro, falta, c.IdConversacion);
            return;
        }

        var destino = await salida.DestinoAsync(c, cancelacion).ConfigureAwait(false);
        await salida
            .DecirAsync(
                c,
                destino,
                plantilla.Componer(datos),
                [.. plantilla.Opciones.OrderBy(o => o.Orden).Select(o => o.Texto)],
                cancelacion,
                tipo: TipoMensaje.Plantilla
            )
            .ConfigureAwait(false);
    }
}
