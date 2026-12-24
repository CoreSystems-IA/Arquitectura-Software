using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Dtos.V1;
using July.Services.Precalificaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Precalificacion;

namespace July.Services.Precalificaciones.Features.Precalificar.V1;

public sealed record PrecalificarPeticion(Guid? IdSolicitud);

public sealed record PrecalificarComando(Guid IdSolicitud) : ICommand<PrecalificacionDto>;

public sealed class PrecalificarValidador : AbstractValidator<PrecalificarPeticion>
{
    public PrecalificarValidador() =>
        RuleFor(p => p.IdSolicitud).Must(id => id is { } v && v != Guid.Empty).WithMessage("Es obligatorio.");
}

/// <summary>CU-08 flujo 2, pasos 63 a 72, A10, A11 y A12.</summary>
public sealed class PrecalificarManejador(
    IReglaRepositorio reglas,
    ISolicitudes solicitudes,
    ISimulaciones simulaciones,
    IProspectos prospectos,
    IEmisiones emisiones,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<PrecalificarComando, PrecalificacionDto>
{
    public async Task<Result<PrecalificacionDto>> HandleAsync(
        PrecalificarComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var id = comando.IdSolicitud;
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(id, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.SolicitudNoEncontrada;
            }

            if (solicitud is not { Estado: EstadoSolicitud.Confirmada, IngresosMensuales: { } ingresos })
            {
                return Errores.SinConfirmar;
            }

            if (solicitud.IdSimulacionElegida is not { } elegida)
            {
                return Errores.SinSimulacion;
            }

            var simulacion = await simulaciones.ObtenerAsync(elegida, cancelacion).ConfigureAwait(false);
            if (simulacion?.IdSolicitud != id || simulacion.Linea != solicitud.Linea)
            {
                return Errores.SimulacionAjena;
            }

            var regla = await reglas.VigenteAsync(cancelacion).ConfigureAwait(false);
            if (regla is null)
            {
                return Errores.SinRegla;
            }

            var prospecto = await prospectos.ObtenerAsync(solicitud.IdProspecto, cancelacion).ConfigureAwait(false);
            if (prospecto is null)
            {
                return Errores.SinProspecto;
            }

            var credito = new Models.SolicitudCredito(
                id,
                elegida,
                ingresos,
                simulacion.CuotaMensual,
                prospecto.Edad,
                prospecto.CondicionSocio
            );
            var resultado = credito.Precalificar(regla);
            var numero = resultado == ResultadoPrecalificacion.ARevisar ? credito.DerivarARevision() : null;

            foreach (var evento in Eventos(credito, solicitud, regla))
            {
                if (!await emisiones.EmitidoAsync(evento.Id, cancelacion).ConfigureAwait(false))
                {
                    await publicador.PublishAsync(evento, cancelacion).ConfigureAwait(false);
                }
            }

            if (await emisiones.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return new PrecalificacionDto(
                    resultado,
                    credito.CapacidadPago,
                    credito.ResultadoCondicionado,
                    credito.Factores,
                    credito.ExplicarResultado(),
                    regla.Version,
                    numero
                );
            }
        }

        return Errores.Cambio;
    }

    private IEnumerable<IntegrationEvent> Eventos(
        Models.SolicitudCredito credito,
        SolicitudLeida solicitud,
        ReglaNegocio regla
    )
    {
        var ahora = reloj.GetUtcNow();

        // Además de lo decidido, la elección y los factores: si MS-06 borró el resultado al cambiar de escenario y
        // se vuelve a él, o si el core ya respondió, el resultado tiene que volver a salir.
        yield return new PrecalificacionEmitida(
            solicitud.IdLead,
            credito.IdSolicitud,
            credito.Resultado!.Value,
            regla.Version
        )
        {
            Id = credito.Identificador(
                $"resultado|{solicitud.SimulacionElegidaEn?.UtcTicks}|{string.Join('|', credito.Factores)}"
            ),
            OcurridoEn = ahora,
            IdSimulacion = credito.IdSimulacion,
            IdRegla = regla.IdRegla,
            CapacidadPago = credito.CapacidadPago,
            ResultadoCondicionado = credito.ResultadoCondicionado,
            Factores = credito.Factores,
            NumeroCasoRevision = credito.NumeroCasoRevision,
        };

        if (credito.NumeroCasoRevision is not { } numero)
        {
            yield break;
        }

        yield return new CasoRevisionAbierto(credito.IdSolicitud, solicitud.IdLead, numero)
        {
            Id = credito.Identificador("caso-abierto"),
            OcurridoEn = ahora,
        };
        yield return new EnviarAviso
        {
            Id = credito.Identificador("aviso"),
            OcurridoEn = ahora,
            RolDestino = RolColaborador.ComiteCredito,
            Contenido = $"Hay un caso de precalificación por revisar: {numero}.",
        };
    }
}
