using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Dtos.V1;

namespace July.Services.Entrega.Features.ConsultarFicha.V1;

/// <summary><c>SoloAsesor</c> con valor: quien pregunta es un asesor y solo ve la de sus leads.</summary>
public sealed record ObtenerFichaConsulta(Guid IdLead, Guid? SoloAsesor) : IQuery<FichaDto>;

public sealed class ObtenerFichaManejador(IFichaRepositorio fichas) : IQueryHandler<ObtenerFichaConsulta, FichaDto>
{
    public async Task<Result<FichaDto>> HandleAsync(ObtenerFichaConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var ficha = await fichas.ObtenerAsync(consulta.IdLead, cancelacion).ConfigureAwait(false);

        // La de otro asesor es «no existe»: no confirma que el lead exista.
        return ficha?.GeneradaEn is null || (consulta.SoloAsesor is { } asesor && ficha.IdAsesor != asesor)
            ? Error.NoEncontrado("MS11.FICHA_NO_ENCONTRADA", "La ficha no existe.")
            : FichaDto.De(ficha);
    }
}
