using System.Security.Claims;
using System.Security.Cryptography;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Seguridad;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Tests.Shared.Seguridad;

/// <summary>
/// Emite JWT internos de prueba para cualquiera de los 8 roles del panel, firmados con una llave que
/// solo existe durante la ejecución. El host bajo prueba configura su validación con <see cref="Llave"/>.
/// </summary>
public static class TokensPrueba
{
    public const string Emisor = "https://identity.july.prueba";

    public static SymmetricSecurityKey Llave { get; } = new(RandomNumberGenerator.GetBytes(32));

    public static string Para(
        RolColaborador rol,
        string audiencia,
        string? agencia = null,
        string? sujeto = null,
        RolColaborador? tambien = null
    )
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, sujeto ?? Guid.NewGuid().ToString()),
            new(ClaimsJuly.Rol, RolesPanel.De(rol)),
        };
        if (tambien is { } segundo)
        {
            claims.Add(new Claim(ClaimsJuly.Rol, RolesPanel.De(segundo)));
        }

        if (agencia is not null)
        {
            claims.Add(new Claim(ClaimsJuly.Agencia, agencia));
        }

        return Firmar(claims, audiencia);
    }

    /// <summary>Un colaborador cuyo token vale en varios destinos, como el que el panel reenvía.</summary>
    public static string ParaAudiencias(
        RolColaborador rol,
        IReadOnlyList<string> audiencias,
        string? sujeto = null,
        string? agencia = null
    )
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, sujeto ?? Guid.NewGuid().ToString()),
            new(ClaimsJuly.Rol, RolesPanel.De(rol)),
        };
        if (agencia is not null)
        {
            claims.Add(new Claim(ClaimsJuly.Agencia, agencia));
        }

        claims.AddRange(audiencias.Select(a => new Claim(JwtRegisteredClaimNames.Aud, a)));
        return Firmar(claims, audiencia: null);
    }

    /// <summary>Token de una llamada entre servicios: identifica al que llama con <c>azp</c>.</summary>
    public static string ParaServicio(string servicio, string audiencia) =>
        Firmar([new(JwtRegisteredClaimNames.Sub, servicio), new(ClaimsJuly.Servicio, servicio)], audiencia);

    /// <summary>Parámetros de validación que aceptan los tokens de esta clase.</summary>
    public static TokenValidationParameters Validacion(string audiencia) =>
        new()
        {
            ValidIssuer = Emisor,
            ValidAudience = audiencia,
            IssuerSigningKey = Llave,
            RoleClaimType = ClaimsJuly.Rol,
        };

    private static string Firmar(List<Claim> claims, string? audiencia)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Emisor,
            Audience = audiencia,
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Llave, SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
