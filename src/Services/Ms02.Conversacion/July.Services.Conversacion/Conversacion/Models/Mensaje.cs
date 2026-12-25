using System.Text.RegularExpressions;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Models;

/// <summary>CLS-01 <c>Mensaje</c>.</summary>
public sealed partial class Mensaje
{
    public const int LargoOpcion = 120;
    public const int LargoAdjunto = 1000;

    private Mensaje() { }

    public Guid IdMensaje { get; private set; }

    public Guid IdConversacion { get; internal set; }

    public string? IdExterno { get; private set; }

    public Emisor Emisor { get; private set; }

    public Guid? IdColaboradorEmisor { get; private set; }

    /// <summary>Nulo: al prospecto.</summary>
    public Guid? IdColaboradorDestino { get; private set; }

    public TipoMensaje Tipo { get; private set; }

    /// <summary>Oracle guarda el texto vacío como nulo.</summary>
    public string? Contenido { get; private set; }

    public DateTimeOffset FechaHora { get; private set; }

    public List<OpcionMensaje> Opciones { get; private set; } = [];

    public List<AdjuntoMensaje> Adjuntos { get; private set; } = [];

    public static Mensaje Crear(
        Emisor emisor,
        TipoMensaje tipo,
        string? contenido,
        DateTimeOffset fechaHora,
        IEnumerable<string>? opciones = null,
        IEnumerable<string>? adjuntos = null,
        string? idExterno = null,
        Guid? colaboradorEmisor = null,
        Guid? colaboradorDestino = null,
        Guid? idMensaje = null
    ) =>
        new()
        {
            IdMensaje = idMensaje ?? Guid.CreateVersion7(),
            IdExterno = idExterno,
            Emisor = emisor,
            IdColaboradorEmisor = colaboradorEmisor,
            IdColaboradorDestino = colaboradorDestino,
            Tipo = tipo,
            Contenido = string.IsNullOrEmpty(contenido) ? null : contenido,
            FechaHora = fechaHora,
            Opciones = (opciones ?? []).Select((o, i) => new OpcionMensaje(i + 1, Recortar(o, LargoOpcion))).ToList(),
            Adjuntos = (adjuntos ?? []).Select((a, i) => new AdjuntoMensaje(i + 1, Recortar(a, LargoAdjunto))).ToList(),
        };

    /// <summary>Cédulas y teléfonos (10 dígitos o más) quedan con sus 4 últimos; un correo, con su inicial y dominio.</summary>
    public static string Enmascarar(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var sinCorreos = Correo().Replace(texto, "$1***@$2");
        return Identificador()
            .Replace(sinCorreos, m => "••••••" + string.Concat(m.Value.Where(char.IsAsciiDigit))[^4..]);
    }

    [GeneratedRegex(@"([^\s@<>()\[\],;:""])[^\s@<>()\[\],;:""]*@([^\s@<>()\[\],;:""]+\.\p{L}{2,})")]
    private static partial Regex Correo();

    [GeneratedRegex("[0-9](?:[ -]*[0-9]){9,}")]
    private static partial Regex Identificador();

    private static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : texto[..largo];
}

public sealed record OpcionMensaje(int Orden, string Texto);

public sealed record AdjuntoMensaje(int Orden, string Url);
