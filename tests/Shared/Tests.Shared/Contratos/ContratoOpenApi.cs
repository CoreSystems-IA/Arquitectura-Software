namespace Tests.Shared.Contratos;

/// <summary>Operaciones de un <c>openapi.yaml</c>, leídas por líneas (rutas a 2 espacios, verbos a 4).</summary>
public static class ContratoOpenApi
{
    private static readonly string[] Verbos = ["get", "post", "put", "patch", "delete"];

    /// <summary>Devuelve «MÉTODO ruta» de cada operación del contrato <c>src/Contracts/openapi/&lt;servicio&gt;</c>.</summary>
    public static IReadOnlyList<string> Operaciones(string servicio)
    {
        var operaciones = new List<string>();
        var ruta = string.Empty;
        var enRutas = false;
        foreach (var linea in File.ReadLines(Path.Combine(Raiz(), "src/Contracts/openapi", servicio, "openapi.yaml")))
        {
            if (linea.Length > 0 && linea[0] is not (' ' or '#'))
            {
                enRutas = linea.StartsWith("paths:", StringComparison.Ordinal);
            }
            else if (enRutas && linea.StartsWith("  /", StringComparison.Ordinal))
            {
                ruta = linea.Trim().TrimEnd(':');
            }
            else if (enRutas && Verbos.FirstOrDefault(v => linea == $"    {v}:") is { } verbo)
            {
                operaciones.Add($"{verbo.ToUpperInvariant()} {ruta}");
            }
        }

        return operaciones;
    }

    /// <summary>La raíz del repositorio, donde está <c>July.slnx</c>.</summary>
    public static string Raiz()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "July.slnx")))
        {
            carpeta = carpeta.Parent;
        }

        return carpeta?.FullName ?? throw new InvalidOperationException("No se encontró July.slnx.");
    }
}
