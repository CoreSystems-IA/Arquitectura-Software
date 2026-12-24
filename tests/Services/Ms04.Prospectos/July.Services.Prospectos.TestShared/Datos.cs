using System.Globalization;
using System.Security.Cryptography;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Prospectos.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Configuration;

namespace July.Services.Prospectos.TestShared;

/// <summary>Datos ficticios generados por código (ninguno queda escrito en el repositorio).</summary>
public static class Datos
{
    public const string Version = "v1";

    private static int _secuencia;

    /// <summary>Llaves que viven solo durante la ejecución; el modelo de EF se cachea con ellas.</summary>
    public static CifradorColumna Cifrador { get; } = CrearCifrador();

    /// <summary>Cédula con dígito verificador correcto, provincia 01 y tercer dígito 0.</summary>
    public static string Cedula()
    {
        var baseCedula = "010" + Siguiente(6);
        var suma = baseCedula.Select((c, i) => (c - '0') * (i % 2 == 0 ? 2 : 1)).Sum(p => p > 9 ? p - 9 : p);
        return baseCedula + ((10 - (suma % 10)) % 10).ToString(CultureInfo.InvariantCulture);
    }

    public static string Telefono() => "09" + Siguiente(8);

    public static string Correo() => $"persona{Siguiente(6)}@ejemplo.test";

    public static Prospecto Whatsapp(string? telefono = null) =>
        Prospecto.Crear(Guid.CreateVersion7(), TipoCanal.Whatsapp, telefono ?? Telefono());

    public static Prospecto Web() => Prospecto.Crear(Guid.CreateVersion7(), TipoCanal.Web);

    public static Prospecto ConConsentimiento(Prospecto? prospecto = null)
    {
        prospecto ??= Web();
        prospecto.RegistrarConsentimiento(true, Version);
        return prospecto;
    }

    private static string Siguiente(int digitos) =>
        Interlocked.Increment(ref _secuencia).ToString(CultureInfo.InvariantCulture).PadLeft(digitos, '0');

    private static CifradorColumna CrearCifrador()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Cifrado:Llaves:1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                    ["Cifrado:LlaveIndice"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                }
            )
            .Build();
        return new CifradorColumna(new ProveedorLlavesConfiguracion(configuracion));
    }
}
