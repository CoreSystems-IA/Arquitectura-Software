using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Dtos.V1;
using July.Services.Notificaciones.Models;

namespace July.Services.Notificaciones.Features.MarcarLeido.V1;

public sealed record MarcarLeidoComando(Guid IdAviso, Lector? Lector) : ICommand<AvisoDto>;

public sealed class MarcarLeidoManejador(IAvisoRepositorio avisos, TimeProvider reloj)
    : ICommandHandler<MarcarLeidoComando, AvisoDto>
{
    public async Task<Result<AvisoDto>> HandleAsync(MarcarLeidoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var aviso = await avisos.ObtenerAsync(comando.IdAviso, cancelacion).ConfigureAwait(false);

        // Uno ajeno es «no existe».
        if (aviso is null || comando.Lector is not { } lector || !lector.Ve(aviso))
        {
            return Error.NoEncontrado("MS13.AVISO_NO_ENCONTRADO", "El aviso no existe.");
        }

        var leido = await avisos.LeidoEnAsync(aviso.Id, lector.IdColaborador, cancelacion).ConfigureAwait(false);
        if (leido is null)
        {
            var dto = AvisoDto.De(aviso, reloj.GetUtcNow());
            avisos.Agregar(new LecturaAviso(aviso.Id, lector.IdColaborador, dto.LeidoEn!.Value));
            if (await avisos.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return dto;
            }

            // Otra petición igual se adelantó.
            leido = await avisos.LeidoEnAsync(aviso.Id, lector.IdColaborador, cancelacion).ConfigureAwait(false);
        }

        return AvisoDto.De(aviso, leido);
    }
}
