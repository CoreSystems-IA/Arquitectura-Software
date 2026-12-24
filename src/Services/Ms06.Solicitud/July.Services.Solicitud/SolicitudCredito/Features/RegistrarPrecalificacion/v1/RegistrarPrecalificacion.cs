using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Precalificacion;
using July.Services.Solicitudes.Contracts;
using Microsoft.Extensions.Logging;

namespace July.Services.Solicitudes.Features.RegistrarPrecalificacion.V1;

/// <summary>Devuelve <c>false</c> si el resultado se ignoró.</summary>
public sealed record RegistrarPrecalificacionComando(PrecalificacionEmitida Emitida) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 2, paso 68: MS-09 calcula y MS-06 guarda. No guarda aquí: el consumidor guarda el resultado y el
/// inbox en una sola transacción.
/// </summary>
public sealed partial class RegistrarPrecalificacionManejador(
    ISolicitudRepositorio solicitudes,
    ILogger<RegistrarPrecalificacionManejador> registro
) : ICommandHandler<RegistrarPrecalificacionComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarPrecalificacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var emitida = comando.Emitida;
        var solicitud = await solicitudes.ObtenerAsync(emitida.IdSolicitud, cancelacion).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Errores.NoEncontrada;
        }

        if (!solicitud.RegistrarPrecalificacion(emitida))
        {
            Ignorada(registro, solicitud.IdSolicitud, emitida.Id);
            return false;
        }

        return true;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Precalificación ignorada en la solicitud {IdSolicitud}: el evento {IdEvento} es de otra simulación o anterior."
    )]
    private static partial void Ignorada(ILogger registro, Guid idSolicitud, Guid idEvento);
}
