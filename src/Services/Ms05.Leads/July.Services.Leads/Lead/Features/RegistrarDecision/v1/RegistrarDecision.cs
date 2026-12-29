using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Entrega;

namespace July.Services.Leads.Features.RegistrarDecision.V1;

public sealed record RegistrarPrioridadComando(PrioridadCalculada Evento) : ICommand<bool>;

public sealed record RegistrarCrmComando(LeadSincronizado Evento) : ICommand<bool>;

public sealed record RegistrarAsesorComando(AsesorAsignado Evento) : ICommand<bool>;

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
public sealed class RegistrarAsesorManejador(ILeadRepositorio repositorio)
    : ICommandHandler<RegistrarAsesorComando, bool>
{
    public async Task<Result<bool>> HandleAsync(RegistrarAsesorComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var lead = await repositorio.ObtenerAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        return lead is null ? Errores.NoEncontrado : lead.RegistrarAsesor(e.IdAsesor, e.FechaAsignacion);
    }
}
