using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using Microsoft.Extensions.Logging;

namespace July.Services.Leads.Features.PrecalificarLead.V1;

/// <summary>Devuelve <c>false</c> si el lead ya había pasado de la precalificación.</summary>
public sealed record PrecalificarLeadComando(Guid IdLead, ResultadoPrecalificacion Resultado) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 2, paso 68. No guarda: el consumidor guarda el estado, el outbox y el inbox en una sola
/// transacción.
/// </summary>
public sealed partial class PrecalificarLeadManejador(
    ILeadRepositorio repositorio,
    IEventPublisher publicador,
    ILogger<PrecalificarLeadManejador> registro
) : ICommandHandler<PrecalificarLeadComando, bool>
{
    public async Task<Result<bool>> HandleAsync(PrecalificarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var lead = await repositorio.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
        if (lead is null)
        {
            return Error.NoEncontrado("MS05.LEAD_NO_ENCONTRADO", "El lead no existe.");
        }

        if (!lead.Precalificar())
        {
            Tardia(registro, lead.IdLead, lead.Estado);
            return false;
        }

        // Con cualquier resultado; MS-11 decide cuáles entrega.
        await publicador
            .PublishAsync(
                new LeadPrecalificado(
                    lead.IdLead,
                    lead.IdProspecto,
                    lead.IdConversacion,
                    lead.LineaCodigo,
                    comando.Resultado
                ),
                cancelacion
            )
            .ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Precalificación tardía: el lead {IdLead} está en {Estado} y no cambia."
    )]
    private static partial void Tardia(ILogger registro, Guid idLead, EstadoLead estado);
}
