using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Dtos.V1;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Auditoria.Features.ConsultarEmbudo.V1;

public sealed record ConsultarEmbudoConsulta(DateTimeOffset? Desde, DateTimeOffset? Hasta) : IQuery<EmbudoDto>;

/// <summary>Cuántos alcanzaron cada etapa; cada uno cuenta una vez. Se calcula sobre la bitácora.</summary>
public sealed class ConsultarEmbudoManejador(IBitacoraRepositorio bitacora)
    : IQueryHandler<ConsultarEmbudoConsulta, EmbudoDto>
{
    public async Task<Result<EmbudoDto>> HandleAsync(ConsultarEmbudoConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var (desde, hasta) = (consulta.Desde, consulta.Hasta);
        Task<int> Contar(string entidad, string atributo, params string[] valores) =>
            bitacora.ContarAsync(entidad, atributo, valores.Length == 0 ? null : valores, desde, hasta, cancelacion);
        Task<int> Leads(params EstadoLead[] estados) =>
            Contar("Lead", "estado", [.. estados.Select(e => ValorCls.De(e))]);

        // Una tras otra: comparten el DbContext.
        return new EmbudoDto(
            await Contar("Conversacion", "canal").ConfigureAwait(false),
            await Contar("Lead", "lineaCredito").ConfigureAwait(false),
            await Contar("SolicitudCredito", "estado", ValorCls.De(EstadoSolicitud.Confirmada)).ConfigureAwait(false),
            await Leads(EstadoLead.Precalificado).ConfigureAwait(false),
            await bitacora.ContarLeadsConCitaAsync(desde, hasta, cancelacion).ConfigureAwait(false),
            await Leads(EstadoLead.Asignado, EstadoLead.EnGestion).ConfigureAwait(false),
            await Leads(EstadoLead.EnGestion).ConfigureAwait(false),
            await Leads(EstadoLead.Desembolsado).ConfigureAwait(false),
            await Leads(EstadoLead.Perdido).ConfigureAwait(false)
        );
    }
}
