using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Shared.Conversaciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Conversaciones.Features.AprobarCambio.V1;

public sealed record AprobarCambioComando(Guid IdParametro, Guid Aprobador) : ICommand<ParametroDto>;

/// <summary><c>aprobarCambio(parametro, aprobador)</c> (CU-08 flujo 2, pasos 9p a 12p).</summary>
public sealed class AprobarCambioManejador(IParametroRepositorio parametros, IEventPublisher publicador)
    : ICommandHandler<AprobarCambioComando, ParametroDto>
{
    public async Task<Result<ParametroDto>> HandleAsync(AprobarCambioComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var (id, aprobador) = comando;
        if (aprobador == Guid.Empty)
        {
            return Errores.SinColaborador;
        }

        var p = await parametros.ObtenerAsync(id, cancelacion).ConfigureAwait(false);
        if (p is null)
        {
            return Errores.ParametroNoEncontrado;
        }

        if (p.AprobadoPor is not null)
        {
            // Repetir la aprobación propia no emite de nuevo.
            return p.Vigente && p.AprobadoPor == aprobador ? ParametroDto.De(p) : Errores.ParametroAprobado;
        }

        if (p.PublicadoPor == aprobador)
        {
            return Error.Prohibido("MS02.MISMA_PERSONA", "Quien propone no puede aprobar.");
        }

        p.Publicar(aprobador);
        await publicador
            .PublishAsync(
                new ValorPublicado(p.IdParametro, p.Clave, p.Valor, p.Version, p.PublicadoPor, aprobador),
                cancelacion
            )
            .ConfigureAwait(false);
        await publicador
            .PublishAsync(
                new EnviarAviso
                {
                    IdColaboradorDestino = p.PublicadoPor,
                    Contenido = $"Se aprobó {p.Clave} = «{p.Valor}». Propuesta {p.IdParametro}.",
                },
                cancelacion
            )
            .ConfigureAwait(false);
        if (await parametros.PublicarAsync(p, cancelacion).ConfigureAwait(false))
        {
            return ParametroDto.De(p);
        }

        // Ganó otra petición: pudo ser una repetición de esta, un rechazo u otra propuesta de la clave.
        return await parametros.ObtenerAsync(id, cancelacion).ConfigureAwait(false) switch
        {
            null => Errores.ParametroNoEncontrado,
            { Vigente: true } actual when actual.AprobadoPor == aprobador => ParametroDto.De(actual),
            _ => Errores.ParametroCambio,
        };
    }
}
