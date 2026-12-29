using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Dtos.V1;

namespace July.Services.Auditoria.Features.ConsultarBitacora.V1;

public sealed record ConsultarBitacoraConsulta(FiltroBitacora Filtro) : IQuery<PaginaBitacoraDto>;

public sealed class ConsultarBitacoraManejador(IBitacoraRepositorio bitacora)
    : IQueryHandler<ConsultarBitacoraConsulta, PaginaBitacoraDto>
{
    public const int Maximo = 200;

    public async Task<Result<PaginaBitacoraDto>> HandleAsync(
        ConsultarBitacoraConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var eventos = await bitacora.ListarAsync(consulta.Filtro, Maximo, cancelacion).ConfigureAwait(false);
        return new PaginaBitacoraDto(
            [.. eventos.Select(EventoDto.De)],
            eventos.Count == Maximo ? eventos[^1].Secuencia : null
        );
    }
}
