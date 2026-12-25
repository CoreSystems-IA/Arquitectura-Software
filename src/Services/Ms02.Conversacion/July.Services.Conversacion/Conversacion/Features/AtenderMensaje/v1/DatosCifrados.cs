using System.Text.RegularExpressions;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Shared.Canales;

namespace July.Services.Conversaciones.Features.AtenderMensaje.V1;

/// <summary>Descifra los datos personales que MS-01 protegió; el resto del texto queda igual.</summary>
public static class DatosCifrados
{
    public static MensajeRecibido Revelar(MensajeRecibido evento, CifradorColumna cifrador) =>
        evento with
        {
            Contenido = Regex.Replace(
                evento.Contenido,
                $"{MensajeRecibido.InicioCifrado}([^{MensajeRecibido.FinCifrado}]*){MensajeRecibido.FinCifrado}",
                m => cifrador.Descifrar(Convert.FromBase64String(m.Groups[1].Value))
            ),
        };
}
