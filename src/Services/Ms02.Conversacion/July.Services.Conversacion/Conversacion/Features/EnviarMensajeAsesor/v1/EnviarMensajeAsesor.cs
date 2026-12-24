using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Models;

namespace July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;

/// <summary>El identificador lo elige quien llama: reintentar no envía dos veces.</summary>
public sealed record MensajeAsesorPeticion(Guid IdMensaje, string? Contenido);

public sealed record EnviarMensajeAsesorComando(Guid IdConversacion, Guid IdAsesor, Guid IdMensaje, string Contenido)
    : ICommand<MensajeDto>;

public sealed class MensajeAsesorValidador : AbstractValidator<MensajeAsesorPeticion>
{
    public const int LargoContenido = 4096;

    public MensajeAsesorValidador()
    {
        RuleFor(p => p.IdMensaje).NotEmpty().WithMessage("Es obligatorio.");
        RuleFor(p => p.Contenido)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(LargoContenido)
            .WithMessage($"Admite hasta {LargoContenido} caracteres.");
    }
}

/// <summary>CU-08 flujo 1, paso 31f: el asesor asignado escribe al prospecto por su canal.</summary>
public sealed class EnviarMensajeAsesorManejador(IConversacionRepositorio conversaciones, Salida salida)
    : ICommandHandler<EnviarMensajeAsesorComando, MensajeDto>
{
    private static readonly Error SinDestino = Error.Externo(
        "MS02.PROSPECTOS_NO_DISPONIBLE",
        "No se pudo obtener el destino del mensaje."
    );

    public async Task<Result<MensajeDto>> HandleAsync(EnviarMensajeAsesorComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var c = await conversaciones.ObtenerAsync(comando.IdConversacion, cancelacion).ConfigureAwait(false);
        if (c is null || c.IdAsesorAsignado != comando.IdAsesor)
        {
            return Errores.NoEncontrada;
        }

        // Antes del destino: repetir responde aunque MS-04 esté caído.
        if (
            await conversaciones.ObtenerMensajeAsync(comando.IdMensaje, cancelacion).ConfigureAwait(false) is { } previo
        )
        {
            return Repetido(previo, comando);
        }

        Destino destino;
        try
        {
            destino = await salida.DestinoAsync(c, cancelacion).ConfigureAwait(false);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return SinDestino;
        }

        await salida
            .DecirAsync(c, destino, comando.Contenido, null, cancelacion, comando.IdAsesor, comando.IdMensaje)
            .ConfigureAwait(false);
        var mensaje = c.Historial[^1];
        if (await conversaciones.GuardarAsync(cancelacion).ConfigureAwait(false))
        {
            return MensajeDto.De(mensaje);
        }

        // Pudo ganar una repetición simultánea de esta misma petición.
        var ganador = await conversaciones.ObtenerMensajeAsync(comando.IdMensaje, cancelacion).ConfigureAwait(false);
        return ganador is null ? Errores.Concurrencia : Repetido(ganador, comando);
    }

    private static Result<MensajeDto> Repetido(Mensaje previo, EnviarMensajeAsesorComando comando) =>
        previo.IdConversacion == comando.IdConversacion && previo.IdColaboradorEmisor == comando.IdAsesor
            ? MensajeDto.De(previo)
            : Errores.MensajeExistente;
}
