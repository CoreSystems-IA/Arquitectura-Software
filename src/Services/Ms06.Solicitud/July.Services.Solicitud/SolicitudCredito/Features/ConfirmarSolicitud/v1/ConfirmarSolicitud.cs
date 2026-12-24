using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;

namespace July.Services.Solicitudes.Features.ConfirmarSolicitud.V1;

public sealed record ConfirmarSolicitudComando(Guid IdSolicitud) : ICommand<SolicitudDto>;

/// <summary>CU-08 flujo 2, pasos 32 y 33.</summary>
public sealed class ConfirmarSolicitudManejador(
    ISolicitudRepositorio solicitudes,
    IProspectos prospectos,
    IEventPublisher publicador
) : ICommandHandler<ConfirmarSolicitudComando, SolicitudDto>
{
    public async Task<Result<SolicitudDto>> HandleAsync(
        ConfirmarSolicitudComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(comando.IdSolicitud, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.NoEncontrada;
            }

            if (solicitud.Estado != EstadoSolicitud.EnCaptura)
            {
                return SolicitudDto.De(solicitud);
            }

            var (campo, _) = await prospectos.PendienteAsync(solicitud, cancelacion).ConfigureAwait(false);
            if (campo is { } falta)
            {
                return Errores.Incompleta(falta);
            }

            solicitud.ActualizarEstado(EstadoSolicitud.Confirmada);
            await publicador
                .PublishAsync(
                    new SolicitudConfirmada(
                        solicitud.IdSolicitud,
                        solicitud.IdLead,
                        solicitud.IdProspecto,
                        solicitud.LineaCodigo
                    ),
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return SolicitudDto.De(solicitud);
            }
        }

        return Errores.Cambio;
    }
}
