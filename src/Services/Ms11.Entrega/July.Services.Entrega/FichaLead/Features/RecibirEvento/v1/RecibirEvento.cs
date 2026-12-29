using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Models;
using July.Services.Shared.Agenda;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Leads;
using July.Services.Shared.Prospectos;

namespace July.Services.Entrega.Features.RecibirEvento.V1;

public sealed record RecibirEventoComando(IntegrationEvent Evento) : ICommand<bool>;

/// <summary>
/// Anota en la ficha lo que pasó; armarla es del trabajo. Llegan repetidos y en cualquier orden, así que
/// cualquiera puede crear la fila. No guarda: lo hace el consumidor, con el inbox.
/// </summary>
public sealed class RecibirEventoManejador(IFichaRepositorio fichas, TimeProvider reloj)
    : ICommandHandler<RecibirEventoComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RecibirEventoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var ahora = reloj.GetUtcNow();
        if (comando.Evento is ConsentimientoRetirado retirado)
        {
            var suyas = await fichas.DelProspectoAsync(retirado.IdProspecto, cancelacion).ConfigureAwait(false);
            foreach (var suya in suyas)
            {
                suya.Revisar(ahora);
            }

            return suyas.Count > 0;
        }

        (Guid idLead, Func<FichaLead, bool> aplicar) = comando.Evento switch
        {
            LeadPrecalificado e => (e.IdLead, (Func<FichaLead, bool>)(f => f.Precalificar(e, ahora))),
            CitaReservada e => (e.IdLead, f => f.RegistrarCita(e.IdCita, e.Agencia, e.FechaHora, e.OcurridoEn, ahora)),
            CitaReprogramada e => (e.IdLead, f =>
                f.RegistrarCita(e.IdCita, e.Agencia, e.FechaHora, e.OcurridoEn, ahora)
            ),
            AsesorAsignado e => (e.IdLead, f => f.RegistrarAsesor(e.IdAsesor, e.FechaAsignacion)),
            CitaConfirmada e => (e.IdLead, f => f.ConfirmarCita(e.OcurridoEn, ahora)),
            ReactivacionesAgotadas e => (e.IdLead, f => f.AgotarReactivaciones(e.OcurridoEn, ahora)),
            LeadCerrado e => (e.IdLead, f => f.Cerrar(e.IdAsesor, e.OcurridoEn, ahora)),
            _ => throw new InvalidOperationException("Evento no esperado."),
        };

        var ficha = await fichas.ObtenerAsync(idLead, cancelacion).ConfigureAwait(false);
        if (ficha is null)
        {
            ficha = FichaLead.Nueva(idLead);
            fichas.Agregar(ficha);
        }

        return aplicar(ficha);
    }
}
