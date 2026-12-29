using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.ListarConversaciones.V1;

public sealed record ListarConversacionesConsulta(Guid IdAsesor) : IQuery<IReadOnlyList<ConversacionResumenDto>>;

/// <summary>Sin mensajes ni texto libre: el detalle es <c>GET /v1/conversaciones/{id}</c>.</summary>
public sealed record ConversacionResumenDto(
    Guid IdConversacion,
    TipoCanal Canal,
    EstadoConversacion Estado,
    string? Linea,
    string? NumeroSeguimiento,
    Guid? IdAsesor,
    DateTimeOffset FechaUltimaActividad
);

public sealed class ListarConversacionesManejador(IConversacionRepositorio conversaciones)
    : IQueryHandler<ListarConversacionesConsulta, IReadOnlyList<ConversacionResumenDto>>
{
    public const int Maximo = 100;

    public async Task<Result<IReadOnlyList<ConversacionResumenDto>>> HandleAsync(
        ListarConversacionesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var filas = await conversaciones.DeAsesorAsync(consulta.IdAsesor, Maximo, cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<ConversacionResumenDto>>([
            .. filas.Select(c => new ConversacionResumenDto(
                c.IdConversacion,
                c.Canal,
                c.Estado,
                c.LineaPropuesta,
                c.NumeroSeguimiento,
                c.IdAsesorAsignado,
                c.FechaUltimaActividad
            )),
        ]);
    }
}
