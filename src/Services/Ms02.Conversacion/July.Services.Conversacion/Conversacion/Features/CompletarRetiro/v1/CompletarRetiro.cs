using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.CompletarRetiro.V1;

/// <summary>Devuelve <c>false</c> si ya no estaba o si otra petición ganó.</summary>
public sealed record CompletarRetiroComando(string Clave) : ICommand<bool>;

public sealed class CompletarRetiroManejador(
    IConversacionRepositorio conversaciones,
    IProspectos prospectos,
    CifradorColumna cifrador,
    AtenderMensajeManejador july
) : ICommandHandler<CompletarRetiroComando, bool>
{
    public async Task<Result<bool>> HandleAsync(CompletarRetiroComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var pendiente = await conversaciones.BuscarRetiroAsync(comando.Clave, cancelacion).ConfigureAwait(false);
        if (pendiente is null)
        {
            return false;
        }

        // En la web la sesión fija el identificador del prospecto.
        var id = AtenderMensajeManejador.IdDeterminista($"web:{pendiente.Clave}");
        if (pendiente.Canal != TipoCanal.Web)
        {
            var telefono = cifrador.Descifrar(Convert.FromBase64String(pendiente.TelefonoCifrado!));
            id = (
                await prospectos
                    .CrearAsync(
                        AtenderMensajeManejador.IdDeterminista($"retiro:{pendiente.Clave}"),
                        pendiente.Canal,
                        telefono,
                        cancelacion
                    )
                    .ConfigureAwait(false)
            ).IdProspecto;
        }

        await Retiro.CompletarAsync(conversaciones, july, pendiente, id, cancelacion).ConfigureAwait(false);
        return await conversaciones.GuardarAsync(cancelacion).ConfigureAwait(false);
    }
}
