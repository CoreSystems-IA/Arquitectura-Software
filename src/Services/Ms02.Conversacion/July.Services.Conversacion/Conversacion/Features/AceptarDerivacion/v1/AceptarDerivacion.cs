using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Conversaciones.Features.AceptarDerivacion.V1;

public sealed record AceptarDerivacionComando(Guid IdConversacion, Guid IdAsesor) : ICommand<ConversacionDto>;

/// <summary>CU-08 flujo 1, pasos 27f a 30f.</summary>
public sealed class AceptarDerivacionManejador(IConversacionRepositorio conversaciones, IEventPublisher publicador)
    : ICommandHandler<AceptarDerivacionComando, ConversacionDto>
{
    public async Task<Result<ConversacionDto>> HandleAsync(
        AceptarDerivacionComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var c = await conversaciones
            .ObtenerConHistorialAsync(comando.IdConversacion, cancelacion)
            .ConfigureAwait(false);
        if (c is null || comando.IdAsesor == Guid.Empty)
        {
            return Errores.NoEncontrada;
        }

        // Repetir la aceptación propia no cambia nada.
        if (c.IdAsesorAsignado == comando.IdAsesor)
        {
            return ConversacionDto.De(c);
        }

        if (c.Estado != EstadoConversacion.Activa || c.UltimoPaso != Pasos.Derivada)
        {
            return Errores.NoDerivada;
        }

        c.Traspasar(comando.IdAsesor);
        c.GuardarAvance(Pasos.Traspasada);
        await publicador
            .PublishAsync(
                new EnviarAviso
                {
                    IdColaboradorDestino = comando.IdAsesor,
                    Contenido = $"Tomaste la conversación {c.IdConversacion}.",
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return await conversaciones.GuardarAsync(cancelacion).ConfigureAwait(false)
            ? ConversacionDto.De(c)
            : Errores.Concurrencia;
    }
}
