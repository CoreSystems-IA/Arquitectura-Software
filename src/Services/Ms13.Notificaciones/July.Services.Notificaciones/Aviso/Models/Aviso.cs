using System.Text.Json.Serialization;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Notificaciones.Models;

[JsonConverter(typeof(ValorClsJson))]
public enum EstadoAviso
{
    [ValorCls("PENDIENTE")]
    Pendiente,

    [ValorCls("ENVIADO")]
    Enviado,

    [ValorCls("FALLIDO")]
    Fallido,
}

/// <summary>Un aviso interno a un rol o a un colaborador. El id es el del comando que lo pidió.</summary>
public sealed class Aviso
{
    public const int LargoAgencia = 10;
    public const int LargoContenido = 2000;

    private Aviso() { }

    public Guid Id { get; private set; }

    public RolColaborador? RolDestino { get; private set; }

    public Guid? IdColaborador { get; private set; }

    public string? Agencia { get; private set; }

    public string Contenido { get; private set; } = string.Empty;

    public EstadoAviso Estado { get; private set; }

    public int Intentos { get; private set; }

    /// <summary>Mientras se envía es el fin de la reclamación: si el proceso cae, al vencer se reenvía.</summary>
    public DateTimeOffset? ProximoIntento { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>Sube con cada cambio: entre dos réplicas solo una reclama el aviso.</summary>
    public int Version { get; private set; }

    /// <summary>Exactamente un destino, algo que decir y textos que quepan.</summary>
    public static bool EsValido(RolColaborador? rol, Guid? colaborador, string? agencia, string? contenido) =>
        rol is null != colaborador is null
        && !string.IsNullOrWhiteSpace(contenido)
        && contenido.Length <= LargoContenido
        && agencia is not { Length: > LargoAgencia };

    public static Aviso Crear(
        Guid id,
        RolColaborador? rol,
        Guid? colaborador,
        string? agencia,
        string contenido,
        DateTimeOffset ahora
    )
    {
        if (!EsValido(rol, colaborador, agencia, contenido))
        {
            throw new ArgumentException("El aviso necesita un solo destino y un contenido.");
        }

        return new()
        {
            Id = id,
            RolDestino = rol,
            IdColaborador = colaborador,
            Agencia = agencia,
            Contenido = contenido,
            ProximoIntento = ahora,
            CreadoEn = ahora,
        };
    }

    public bool Toca(DateTimeOffset ahora) => Estado == EstadoAviso.Pendiente && ProximoIntento <= ahora;

    public void Reclamar(DateTimeOffset hasta)
    {
        ProximoIntento = hasta;
        Version++;
    }

    public EnvioAviso Enviado(DateTimeOffset ahora)
    {
        (Estado, ProximoIntento) = (EstadoAviso.Enviado, null);
        return Intento(EstadoAviso.Enviado, null, ahora);
    }

    /// <summary>Con el intento número <paramref name="maximo"/> queda FALLIDO; antes, espera el doble cada vez.</summary>
    public EnvioAviso Fallar(string motivo, int maximo, TimeSpan esperaInicial, DateTimeOffset ahora)
    {
        var envio = Intento(EstadoAviso.Fallido, motivo, ahora);
        (Estado, ProximoIntento) =
            Intentos < maximo
                ? (Estado, ahora + (esperaInicial * Math.Pow(2, Math.Min(Intentos - 1, 20))))
                : (EstadoAviso.Fallido, (DateTimeOffset?)null);
        return envio;
    }

    private EnvioAviso Intento(EstadoAviso resultado, string? motivo, DateTimeOffset ahora)
    {
        Version++;
        return new(Id, ++Intentos, ahora, resultado, motivo);
    }
}

/// <summary>Cada intento de envío (criterio 2). <c>Motivo</c> es un código, nunca datos.</summary>
public sealed record EnvioAviso(Guid IdAviso, int Intento, DateTimeOffset Fecha, EstadoAviso Resultado, string? Motivo);

/// <summary>Un aviso a un rol lo lee cada persona por su cuenta.</summary>
public sealed record LecturaAviso(Guid IdAviso, Guid IdColaborador, DateTimeOffset LeidoEn);
