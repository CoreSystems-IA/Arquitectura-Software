using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.CompletarRetiro.V1;

/// <summary>El retiro pendiente, para el trabajo y para quien atiende el siguiente mensaje.</summary>
internal static class Retiro
{
    public static string Clave(MensajeRecibido entrada, CifradorColumna cifrador)
    {
        if (entrada.Canal == TipoCanal.Web)
        {
            return entrada.HuellaSesion!.ToLowerInvariant();
        }

        var telefono = cifrador.Descifrar(Convert.FromBase64String(entrada.TelefonoCifrado!));
        return Convert.ToHexStringLower(cifrador.Indice(telefono));
    }

    /// <summary>
    /// Lo registra en MS-04 y lo confirma. Sin una conversación con aviso no había nada que aceptar: solo se borra.
    /// No guarda; si MS-04 falla, se propaga y la fila queda.
    /// </summary>
    public static async Task CompletarAsync(
        IConversacionRepositorio conversaciones,
        AtenderMensajeManejador july,
        RetiroPendiente pendiente,
        Guid idProspecto,
        CancellationToken cancelacion
    )
    {
        var conversacion = await conversaciones
            .UltimaConAvisoAsync(idProspecto, pendiente.Canal, cancelacion)
            .ConfigureAwait(false);
        if (conversacion is not null)
        {
            var destino = new Destino(
                pendiente.TelefonoCifrado,
                pendiente.Canal == TipoCanal.Web ? pendiente.Clave : null
            );
            await july.RetirarAsync(
                    new(conversacion, destino, TipoMensaje.Texto, string.Empty, string.Empty, Guid.Empty),
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        conversaciones.Quitar(pendiente);
    }
}
