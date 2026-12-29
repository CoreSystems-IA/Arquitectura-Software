using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;

namespace July.Services.Asignacion.Features.MarcarDisponibilidad.V1;

public sealed record DisponibilidadPeticion(bool? Disponible);

public sealed record MarcarDisponibilidadComando(Guid IdAsesor, bool Disponible) : ICommand<ColaboradorDto>;

/// <summary>Lo marca el propio asesor: el identificador sale de su token.</summary>
public sealed class MarcarDisponibilidadManejador(IColaboradorRepositorio colaboradores)
    : ICommandHandler<MarcarDisponibilidadComando, ColaboradorDto>
{
    private const int Intentos = 3;

    public async Task<Result<ColaboradorDto>> HandleAsync(
        MarcarDisponibilidadComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Intentos; intento++)
        {
            if (
                await colaboradores.ObtenerAsync(comando.IdAsesor, cancelacion).ConfigureAwait(false)
                is not AsesorComercial asesor
            )
            {
                return Error.NoEncontrado("MS12.ASESOR_NO_REGISTRADO", "Aún no está registrado como asesor.");
            }

            if (asesor.Disponible == comando.Disponible)
            {
                return ColaboradorDto.De(asesor);
            }

            asesor.MarcarDisponibilidad(comando.Disponible);
            if (await colaboradores.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ColaboradorDto.De(asesor);
            }
        }

        return Error.Conflicto("MS12.COLABORADOR_CAMBIO", "Otro cambio se adelantó; vuelva a intentarlo.");
    }
}
