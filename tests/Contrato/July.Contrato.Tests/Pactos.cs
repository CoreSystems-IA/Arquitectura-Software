using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using PactNet;

namespace July.Contrato.Tests;

/// <summary>Lo común de los pactos: sin telemetría, sin broker y en la salida de la prueba.</summary>
internal static class Pactos
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Carpeta nueva en cada llamada: consumidor y proveedor generan cada uno el suyo y ninguna prueba depende de
    /// otra.
    /// </summary>
    public static PactConfig Configuracion() =>
        new()
        {
            PactDir = Path.Combine(AppContext.BaseDirectory, "pacts", Guid.NewGuid().ToString("N")),
            DefaultJsonSettings = Json,
            LogLevel = PactLogLevel.Warn,
        };

    public static FileInfo Archivo(PactConfig config, string consumidor, string proveedor) =>
        new(Path.Combine(config.PactDir, $"{consumidor}-{proveedor}.json"));

    /// <summary>
    /// La biblioteca nativa de Pact envía métricas salvo con esta variable. En Linux y macOS
    /// <see cref="Environment.SetEnvironmentVariable(string, string?)"/> no llega al código nativo.
    /// </summary>
#pragma warning disable CA2255 // Es un ejecutable de pruebas: tiene que valer antes de cargar Pact.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void SinTelemetria()
    {
        const string Variable = "PACT_DO_NOT_TRACK";
        Environment.SetEnvironmentVariable(Variable, "1");
        if (!OperatingSystem.IsWindows() && Definir([.. "PACT_DO_NOT_TRACK\0"u8], [.. "1\0"u8], 1) != 0)
        {
            throw new InvalidOperationException("No se pudo desactivar la telemetría de Pact.");
        }
    }

    // Bytes terminados en nulo: sin cadenas que convertir ni código «unsafe».
    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int Definir(byte[] nombre, byte[] valor, int sobrescribir);
}
