using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Auditoria.Models;

/// <summary>Fila de <c>evento</c> (DAT-02): de solo inserción y encadenada con SHA-256.</summary>
public sealed class EventoBitacora
{
    public const string HuellaAlterada = "huella alterada";
    public const string CadenaRota = "cadena rota";

    private EventoBitacora() { }

    public long IdEvento { get; private set; }

    public long Secuencia { get; private set; }

    public DateTimeOffset OcurridoEn { get; private set; }

    public string Entidad { get; private set; } = string.Empty;

    public Guid IdEntidad { get; private set; }

    public string Atributo { get; private set; } = string.Empty;

    public string? ValorAnterior { get; private set; }

    public string? ValorNuevo { get; private set; }

    public string Metodo { get; private set; } = string.Empty;

    public string? Paso { get; private set; }

    public string? Capacidad { get; private set; }

    public TipoAgente Agente { get; private set; }

    public Guid? IdColaborador { get; private set; }

    public Guid? IdMensajeOrigen { get; private set; }

    public byte[]? HashAnterior { get; private set; }

    public byte[] Hash { get; private set; } = [];

    public static EventoBitacora Anotar(Anotacion anotacion, DateTimeOffset ocurridoEn)
    {
        ArgumentNullException.ThrowIfNull(anotacion);
        if ((anotacion.Agente == TipoAgente.Colaborador) != (anotacion.IdColaborador is not null))
        {
            throw new ArgumentException("Solo el agente COLABORADOR lleva idColaborador, y siempre.");
        }

        // Microsegundos en UTC, como fn_evento_hash: así lo leído de Oracle da la misma huella.
        var utc = ocurridoEn.UtcDateTime;
        return new EventoBitacora
        {
            OcurridoEn = new DateTimeOffset(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero),
            Entidad = anotacion.Entidad,
            IdEntidad = anotacion.IdEntidad,
            Atributo = anotacion.Atributo,
            ValorNuevo = anotacion.Valor,
            Metodo = anotacion.Metodo,
            Paso = anotacion.Paso,
            Capacidad = anotacion.Capacidad,
            Agente = anotacion.Agente,
            IdColaborador = anotacion.IdColaborador,
            IdMensajeOrigen = anotacion.IdMensajeOrigen,
        };
    }

    /// <summary>Le da su lugar en la cadena, detrás de <paramref name="anterior"/>.</summary>
    public void Encadenar(long secuenciaAnterior, byte[]? anterior, string? valorAnterior)
    {
        Secuencia = secuenciaAnterior + 1;
        HashAnterior = anterior;
        ValorAnterior = valorAnterior;
        Hash = CalcularHash();
    }

    /// <summary>El mismo orden de campos que <c>fn_evento_hash</c> de DAT-02.</summary>
    public byte[] CalcularHash() =>
        SHA256.HashData(
            Encoding.UTF8.GetBytes(
                string.Join(
                    '|',
                    HashAnterior is null ? string.Empty : Convert.ToHexStringLower(HashAnterior),
                    Secuencia.ToString(CultureInfo.InvariantCulture),
                    OcurridoEn.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
                    Entidad,
                    IdEntidad.ToString(),
                    Atributo,
                    ValorAnterior,
                    ValorNuevo,
                    Metodo,
                    Paso,
                    Capacidad,
                    ValorCls.De(Agente),
                    IdColaborador?.ToString(),
                    IdMensajeOrigen?.ToString()
                )
            )
        );

    /// <summary><c>null</c> si la fila sigue a la anterior y no ha cambiado.</summary>
    public string? Revisar(long secuenciaAnterior, byte[]? hashAnterior)
    {
        if (!Hash.AsSpan().SequenceEqual(CalcularHash()))
        {
            return HuellaAlterada;
        }

        var sigue =
            Secuencia == secuenciaAnterior + 1 && (HashAnterior ?? []).AsSpan().SequenceEqual(hashAnterior ?? []);
        return sigue ? null : CadenaRota;
    }
}
