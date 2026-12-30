using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Solicitudes;

namespace July.Services.Leads.Features.RegistrarDecision.V1;

public sealed record RegistrarPrioridadComando(PrioridadCalculada Evento) : ICommand<bool>;

public sealed record RegistrarCrmComando(LeadSincronizado Evento) : ICommand<bool>;

public sealed record RegistrarAsesorComando(AsesorAsignado Evento) : ICommand<bool>;

public sealed record RegistrarAceptacionComando(AsignacionAceptada Evento) : ICommand<bool>;

public sealed record RegistrarReactivacionComando(ReactivacionSolicitada Evento) : ICommand<bool>;

public sealed record RegistrarResolucionComando(SolicitudResuelta Evento) : ICommand<bool>;

/// <summary>
/// <c>Lead</c> solo lo escribe MS-05: guarda lo que decidió MS-11. No guarda: lo hace el consumidor, con el inbox.
/// Devuelve <c>false</c> si el evento es viejo.
/// </summary>
public sealed class RegistrarPrioridadManejador(ILeadRepositorio repositorio)
    : ICommandHandler<RegistrarPrioridadComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarPrioridadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        return lead is null ? Errores.NoEncontrado : lead.RegistrarPrioridad(e.Prioridad, e.IdRegla, e.OcurridoEn);
    }
}

/// <summary>El idCRM que consiguió MS-11. <c>false</c> si no hay que anotar nada.</summary>
public sealed class RegistrarCrmManejador(ILeadRepositorio repositorio) : ICommandHandler<RegistrarCrmComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarCrmComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        if (lead is null)
        {
            return Errores.NoEncontrado;
        }

        // Sin idCrm: ese registro del CRM ya es de otro lead del mismo prospecto.
        return e.IdCrm is { } idCrm && lead.VincularCrm(idCrm, e.OcurridoEn);
    }
}

/// <summary>Lo que decidió MS-12: el asesor asignado, del que salen las lecturas de cada asesor.</summary>
public sealed class RegistrarAsesorManejador(ILeadRepositorio repositorio, IEventPublisher publicador)
    : ICommandHandler<RegistrarAsesorComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarAsesorComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        if (lead is null)
        {
            return Errores.NoEncontrado;
        }

        if (!lead.RegistrarAsesor(e.IdAsesor, e.IdRegla, e.FechaAsignacion))
        {
            return false;
        }

        await publicador.PublishAsync(lead.Asignado(), cancelacion).ConfigureAwait(false);
        return true;
    }
}

/// <summary>
/// Paso 19. La aceptación puede adelantarse a la asignación: trae la fecha y la regla para registrarla.
/// </summary>
public sealed class RegistrarAceptacionManejador(ILeadRepositorio repositorio, IEventPublisher publicador)
    : ICommandHandler<RegistrarAceptacionComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarAceptacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        if (lead is null)
        {
            return Errores.NoEncontrado;
        }

        if (e is { FechaAsignacion: { } fecha, IdRegla: { } regla } && lead.RegistrarAsesor(e.IdAsesor, regla, fecha))
        {
            await publicador.PublishAsync(lead.Asignado(), cancelacion).ConfigureAwait(false);
        }

        return lead.AceptarAsignacion(e.IdAsesor, e.FechaAsignacion);
    }
}

/// <summary>El intento de reactivación que contó MS-12 (paso 33e).</summary>
public sealed class RegistrarReactivacionManejador(ILeadRepositorio repositorio)
    : ICommandHandler<RegistrarReactivacionComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarReactivacionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        return lead is null ? Errores.NoEncontrado : lead.Reactivar(e.Intento);
    }
}

/// <summary>La resolución del Comité (paso 47): sin APROBADA no se cierra como DESEMBOLSADO.</summary>
public sealed class RegistrarResolucionManejador(ILeadRepositorio repositorio)
    : ICommandHandler<RegistrarResolucionComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarResolucionComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        return lead is null ? Errores.NoEncontrado : e.Estado == EstadoSolicitud.Aprobada && lead.RegistrarAprobacion();
    }
}

file static class Eventos
{
    public static LeadAsignado Asignado(this Models.Lead lead) =>
        new(
            lead.IdLead,
            lead.IdProspecto,
            lead.IdConversacion,
            lead.IdAsesor!.Value,
            lead.IdReglaEnrutamiento!.Value,
            lead.FechaAsignacion!.Value
        );
}
