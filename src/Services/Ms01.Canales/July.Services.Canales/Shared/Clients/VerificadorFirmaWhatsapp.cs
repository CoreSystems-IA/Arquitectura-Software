using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using July.Services.Canales.Contracts;
using July.Services.Canales.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Canales.Shared.Clients;

/// <summary>
/// <c>X-Hub-Signature-256</c> de Meta: <c>sha256=</c> y el HMAC-SHA256 del cuerpo crudo con el secreto de la
/// app, en hexadecimal. Sin secreto falla cerrado: rechaza todo.
/// </summary>
public sealed partial class VerificadorFirmaWhatsapp : IVerificadorFirmaWhatsapp
{
    private const string Prefijo = "sha256=";

    private readonly byte[] _secreto;
    private readonly bool _omitir;

    public VerificadorFirmaWhatsapp(
        IOptions<OpcionesCanales> opciones,
        IHostEnvironment entorno,
        ILogger<VerificadorFirmaWhatsapp> registro
    )
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _omitir = opciones.Value.OmitirFirmaWebhook && entorno.IsDevelopment();
        var secreto = opciones.Value.SecretoAppWhatsapp;
        _secreto = string.IsNullOrWhiteSpace(secreto) ? [] : Encoding.UTF8.GetBytes(secreto);
        if (_secreto.Length == 0 && !_omitir)
        {
            SinSecreto(registro);
        }
    }

    public bool VerificarAutenticidad(ReadOnlyMemory<byte> cuerpo, string? firma)
    {
        if (_omitir)
        {
            return true;
        }

        if (
            _secreto.Length == 0
            || firma is null
            || firma.Length != Prefijo.Length + (HMACSHA256.HashSizeInBytes * 2)
            || !firma.StartsWith(Prefijo, StringComparison.Ordinal)
        )
        {
            return false;
        }

        Span<byte> recibida = stackalloc byte[HMACSHA256.HashSizeInBytes];
        if (Convert.FromHexString(firma.AsSpan(Prefijo.Length), recibida, out _, out _) != OperationStatus.Done)
        {
            return false;
        }

        Span<byte> esperada = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(_secreto, cuerpo.Span, esperada);
        return CryptographicOperations.FixedTimeEquals(esperada, recibida);
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Falta Canales:SecretoAppWhatsapp: se rechazará todo webhook de WhatsApp."
    )]
    private static partial void SinSecreto(ILogger registro);
}
