using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Solicitudes;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;

namespace July.Services.Solicitudes.Features.ResolverSolicitud.V1;

public sealed record EnviarAResolucionComando(Guid IdSolicitud, Guid IdAsesor) : ICommand<ResolucionDto>;

public sealed record ResolverSolicitudPeticion(string? Estado);

public sealed record ResolverSolicitudComando(Guid IdSolicitud, EstadoSolicitud Estado, Guid IdColaborador)
    : ICommand<ResolucionDto>;

public sealed class ResolverSolicitudValidador : AbstractValidator<ResolverSolicitudPeticion>
{
    public ResolverSolicitudValidador() =>
        RuleFor(p => p.Estado)
            .Must(e => e == ValorCls.De(EstadoSolicitud.Aprobada) || e == ValorCls.De(EstadoSolicitud.Negada))
            .WithMessage("Debe ser APROBADA o NEGADA.");
}

/// <summary>CU-08 flujo 3, pasos 43 a 45. Solo el asesor del lead; repetir no vuelve a avisar.</summary>
public sealed class EnviarAResolucionManejador(
    ISolicitudRepositorio solicitudes,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<EnviarAResolucionComando, ResolucionDto>
{
    public async Task<Result<ResolucionDto>> HandleAsync(
        EnviarAResolucionComando comando,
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

            var asesor = await solicitudes.AsesorDeAsync(solicitud.IdLead, cancelacion).ConfigureAwait(false);
            if (asesor?.IdAsesor != comando.IdAsesor)
            {
                return Errores.NoEsSuAsesor;
            }

            if (solicitud.Estado == EstadoSolicitud.EnCaptura)
            {
                return Errores.SinConfirmar;
            }

            if (solicitud.Estado != EstadoSolicitud.Confirmada)
            {
                return ResolucionDto.De(solicitud);
            }

            if (!solicitud.AdmiteResolucion)
            {
                return Errores.SinPrecalificacion;
            }

            solicitud.ActualizarEstado(EstadoSolicitud.EnResolucion);
            var ahora = reloj.GetUtcNow();
            await publicador
                .PublishAsync(
                    new SolicitudEnResolucion(solicitud.IdSolicitud, solicitud.IdLead, comando.IdAsesor)
                    {
                        OcurridoEn = ahora,
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            await publicador
                .PublishAsync(
                    new EnviarAviso
                    {
                        OcurridoEn = ahora,
                        RolDestino = RolColaborador.ComiteCredito,
                        Contenido =
                            $"La solicitud {solicitud.IdSolicitud} del lead {solicitud.IdLead} espera resolución.",
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ResolucionDto.De(solicitud);
            }
        }

        return Errores.Cambio;
    }
}

/// <summary>CU-08 flujo 3, pasos 46 a 48. MS-12 avisa al asesor (paso 49).</summary>
public sealed class ResolverSolicitudManejador(
    ISolicitudRepositorio solicitudes,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ResolverSolicitudComando, ResolucionDto>
{
    public async Task<Result<ResolucionDto>> HandleAsync(
        ResolverSolicitudComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.IdColaborador == Guid.Empty)
        {
            return Errores.SinColaborador;
        }

        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(comando.IdSolicitud, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.NoEncontrada;
            }

            if (solicitud.Estado is EstadoSolicitud.Aprobada or EstadoSolicitud.Negada)
            {
                return solicitud.Estado == comando.Estado ? ResolucionDto.De(solicitud) : Errores.YaResuelta;
            }

            if (solicitud.Estado != EstadoSolicitud.EnResolucion)
            {
                return Errores.SinResolucion;
            }

            solicitud.ActualizarEstado(comando.Estado);
            await publicador
                .PublishAsync(
                    new SolicitudResuelta(
                        solicitud.IdSolicitud,
                        solicitud.IdLead,
                        solicitud.Estado,
                        comando.IdColaborador
                    )
                    {
                        OcurridoEn = reloj.GetUtcNow(),
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ResolucionDto.De(solicitud);
            }
        }

        return Errores.Cambio;
    }
}
