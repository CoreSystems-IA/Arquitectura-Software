using July.Services.Canales.Contracts;
using July.Services.Canales.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Shared.Clients;

/// <summary>Falla cerrado mientras no exista la firma real (SCRUM-59).</summary>
public sealed class VerificadorFirmaPendiente(IOptions<OpcionesCanales> opciones, IHostEnvironment entorno)
    : IVerificadorFirmaWhatsapp
{
    public bool VerificarAutenticidad(ReadOnlyMemory<byte> cuerpo, string? firma) =>
        opciones.Value.OmitirFirmaWebhook && entorno.IsDevelopment();
}
