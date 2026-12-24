using System.Globalization;

namespace July.Services.Conversaciones.Models;

/// <summary>
/// CLS-01 <c>Parametro : Configuracion</c>: un valor que cambia por regulación. Está pendiente hasta que otra persona
/// lo publica; lo aprobado no se modifica ni se borra.
/// </summary>
public sealed class Parametro
{
    public const int LargoClave = 60;
    public const int LargoValor = 200;
    public const int LargoVersion = 20;

    private Parametro() { }

    public Guid IdParametro { get; private set; }

    public string Clave { get; private set; } = string.Empty;

    public string Valor { get; private set; } = string.Empty;

    public string Version { get; private set; } = string.Empty;

    public bool Vigente { get; private set; }

    /// <summary>Quien propone.</summary>
    public Guid PublicadoPor { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }

    public Guid? AprobadoPor { get; private set; }

    public static Parametro Proponer(
        Guid idParametro,
        string clave,
        string valor,
        string version,
        Guid publicadoPor,
        DateTimeOffset ahora
    ) =>
        new()
        {
            IdParametro = idParametro,
            Clave = clave,
            Valor = valor,
            Version = version,
            PublicadoPor = publicadoPor,
            PublicadoEn = ahora,
        };

    /// <summary>La que sigue a la mayor: un rechazo borra la fila, así que contarlas repetiría versiones.</summary>
    public static string SiguienteVersion(IEnumerable<string> versiones) =>
        $"v{versiones.Select(v => int.Parse(v.AsSpan(1), CultureInfo.InvariantCulture)).DefaultIfEmpty().Max() + 1}";

    public void Publicar(Guid aprobador)
    {
        ExigirPendiente();
        if (aprobador == Guid.Empty || aprobador == PublicadoPor)
        {
            throw new InvalidOperationException("Aprueba una persona distinta de la que propone.");
        }

        AprobadoPor = aprobador;
        Vigente = true;
    }

    /// <summary>Solo comprueba que se pueda: la fila la borra el repositorio.</summary>
    public void Descartar() => ExigirPendiente();

    private void ExigirPendiente()
    {
        if (AprobadoPor is not null)
        {
            throw new InvalidOperationException("La propuesta ya está aprobada.");
        }
    }
}
