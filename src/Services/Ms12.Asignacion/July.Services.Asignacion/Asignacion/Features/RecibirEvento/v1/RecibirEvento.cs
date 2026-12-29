using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Shared.Agenda;
using July.Services.Shared.Entrega;
using July.Services.Shared.Leads;
using Microsoft.Extensions.Options;

namespace July.Services.Asignacion.Features.RecibirEvento.V1;

public sealed record RecibirEventoComando(IntegrationEvent Evento) : ICommand<bool>;

/// <summary>
/// Anota lo que pasó; asignar es del trabajo. Llegan repetidos y en cualquier orden, así que cualquiera puede
/// crear la fila. No guarda: lo hace el consumidor, con el inbox.
/// </summary>
public sealed class RecibirEventoManejador(
    IAsignacionRepositorio asignaciones,
    TimeProvider reloj,
    IOptions<OpcionesAsignacion> opciones
) : ICommandHandler<RecibirEventoComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RecibirEventoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var ahora = reloj.GetUtcNow();
        var espera = opciones.Value.EsperaCita;
        (Guid idLead, Action<Models.Asignacion> aplicar) = comando.Evento switch
        {
            LeadSincronizado e => (
                e.IdLead,
                (Action<Models.Asignacion>)(
                    a => a.Activar(e.IdConversacion, e.IdProspecto, e.Linea, e.Estado, ahora, espera)
                )
            ),
            // A3: aunque el CRM falle, continúa en el paso 13.
            SincronizacionFallida e => (e.IdLead, a =>
                a.Activar(e.IdConversacion, e.IdProspecto, e.Linea, e.Estado, ahora, espera)
            ),
            CitaReservada e => (e.IdLead, a => a.RegistrarCita(e.Agencia, e.OcurridoEn, ahora)),
            CitaReprogramada e => (e.IdLead, a => a.RegistrarCita(e.Agencia, e.OcurridoEn, ahora)),
            CitaConfirmada e => (e.IdLead, a => a.RegistrarCita(e.Agencia, e.OcurridoEn, ahora)),
            RecordatorioSinRespuesta e => (e.IdLead, a =>
                a.RegistrarSinRespuesta(e.IdCita, e.Agencia, e.FechaHora, e.OcurridoEn, ahora)
            ),
            LeadCerrado e => (e.IdLead, a => a.Cerrar()),
            _ => throw new InvalidOperationException("Evento no esperado."),
        };

        var asignacion = await asignaciones.ObtenerAsync(idLead, cancelacion).ConfigureAwait(false);
        if (asignacion is null)
        {
            asignacion = Models.Asignacion.Nueva(idLead, ahora);
            asignaciones.Agregar(asignacion);
        }

        aplicar(asignacion);
        return true;
    }
}
