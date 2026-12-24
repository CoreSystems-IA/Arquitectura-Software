using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;

namespace July.Services.Solicitudes.Features.ElegirSimulacion.V1;

public sealed record ElegirSimulacionPeticion(Guid? IdSimulacion);

public sealed record ElegirSimulacionComando(Guid IdSolicitud, Guid IdSimulacion) : ICommand<SolicitudDto>;

public sealed class ElegirSimulacionValidador : AbstractValidator<ElegirSimulacionPeticion>
{
    public ElegirSimulacionValidador() =>
        RuleFor(p => p.IdSimulacion).Must(id => id is { } v && v != Guid.Empty).WithMessage("Es obligatorio.");
}

/// <summary>CU-08 flujo 2, pasos 50 y 51.</summary>
public sealed class ElegirSimulacionManejador(
    ISolicitudRepositorio solicitudes,
    ISimulaciones simulaciones,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ElegirSimulacionComando, SolicitudDto>
{
    public async Task<Result<SolicitudDto>> HandleAsync(ElegirSimulacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(comando.IdSolicitud, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.NoEncontrada;
            }

            if (solicitud.Estado != EstadoSolicitud.Confirmada)
            {
                return Errores.SinConfirmar;
            }

            if (solicitud.IdSimulacionElegida == comando.IdSimulacion)
            {
                return SolicitudDto.De(solicitud);
            }

            var simulacion = await simulaciones.ObtenerAsync(comando.IdSimulacion, cancelacion).ConfigureAwait(false);
            if (simulacion?.IdSolicitud != solicitud.IdSolicitud || simulacion.Linea != solicitud.LineaCodigo)
            {
                return Errores.SimulacionAjena;
            }

            solicitud.Elegir(comando.IdSimulacion, reloj.GetUtcNow());
            await publicador
                .PublishAsync(
                    new EscenarioElegido(solicitud.IdSolicitud, solicitud.IdLead, comando.IdSimulacion),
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
