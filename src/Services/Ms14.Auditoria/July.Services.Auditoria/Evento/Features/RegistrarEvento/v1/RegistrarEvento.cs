using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Models;

namespace July.Services.Auditoria.Features.RegistrarEvento.V1;

public sealed record RegistrarEventoComando(EventoAuditado Evento) : ICommand<bool>;

/// <summary>No guarda: lo hace el consumidor, junto con la marca del inbox.</summary>
public sealed class RegistrarEventoManejador(IBitacoraRepositorio bitacora)
    : ICommandHandler<RegistrarEventoComando, bool>
{
    public Task<Result<bool>> HandleAsync(RegistrarEventoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var evento = comando.Evento;
        bitacora.Agregar(evento.Anotaciones.Select(a => EventoBitacora.Anotar(a, evento.OcurridoEn)), evento.Vinculos);
        return Task.FromResult<Result<bool>>(true);
    }
}
