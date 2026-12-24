using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Shared.Notificaciones;

namespace July.Services.Conversaciones.Features.RechazarCambio.V1;

public sealed record RechazarCambioComando(Guid IdParametro, Guid Aprobador) : ICommand<ParametroDto>;

/// <summary><c>rechazarCambio</c> (CU-08 flujo 2, pasos 9q a 12q). Devuelve la propuesta descartada.</summary>
public sealed class RechazarCambioManejador(IParametroRepositorio parametros, IEventPublisher publicador)
    : ICommandHandler<RechazarCambioComando, ParametroDto>
{
    public async Task<Result<ParametroDto>> HandleAsync(RechazarCambioComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.Aprobador == Guid.Empty)
        {
            return Errores.SinColaborador;
        }

        var p = await parametros.ObtenerAsync(comando.IdParametro, cancelacion).ConfigureAwait(false);
        if (p is null)
        {
            return Errores.ParametroNoEncontrado;
        }

        if (p.AprobadoPor is not null)
        {
            return Errores.ParametroAprobado;
        }

        p.Descartar();
        await publicador
            .PublishAsync(
                new EnviarAviso
                {
                    IdColaboradorDestino = p.PublicadoPor,
                    Contenido = $"Se rechazó {p.Clave} = «{p.Valor}». Propuesta {p.IdParametro}.",
                },
                cancelacion
            )
            .ConfigureAwait(false);
        if (await parametros.DescartarAsync(p, cancelacion).ConfigureAwait(false))
        {
            return ParametroDto.De(p);
        }

        return await parametros.ObtenerAsync(comando.IdParametro, cancelacion).ConfigureAwait(false) is null
            ? Errores.ParametroNoEncontrado
            : Errores.ParametroAprobado;
    }
}
