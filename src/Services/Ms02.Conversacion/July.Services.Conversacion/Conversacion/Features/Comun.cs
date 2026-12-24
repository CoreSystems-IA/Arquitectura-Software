using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Canales;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features;

/// <summary>A dónde se envía: el teléfono cifrado o la huella de la sesión.</summary>
public sealed record Destino(string? TelefonoCifrado, string? HuellaSesion);

/// <summary>Lo que se le dice al prospecto: se guarda en el historial y sale por MS-01 (outbox).</summary>
public sealed class Salida(
    IEventPublisher publicador,
    IProspectos prospectos,
    CifradorColumna cifrador,
    TimeProvider reloj
)
{
    public async Task DecirAsync(
        Conversacion conversacion,
        Destino destino,
        string texto,
        IReadOnlyList<string>? opciones,
        CancellationToken cancelacion,
        Guid? asesor = null,
        Guid? idMensaje = null,
        TipoMensaje tipo = TipoMensaje.Texto
    )
    {
        ArgumentNullException.ThrowIfNull(conversacion);
        ArgumentNullException.ThrowIfNull(destino);
        var mensaje = Mensaje.Crear(
            asesor is null ? Emisor.July : Emisor.Asesor,
            tipo,
            texto,
            reloj.GetUtcNow(),
            opciones,
            colaboradorEmisor: asesor,
            idMensaje: idMensaje
        );
        conversacion.RegistrarMensaje(mensaje);
        await publicador
            .PublishAsync(
                new EnviarMensaje(
                    mensaje.IdMensaje,
                    conversacion.IdConversacion,
                    conversacion.Canal,
                    destino.TelefonoCifrado,
                    destino.HuellaSesion,
                    tipo,
                    texto,
                    opciones ?? [],
                    []
                ),
                cancelacion
            )
            .ConfigureAwait(false);
    }

    /// <summary>Cuando no hay un mensaje entrante del que copiar el destino.</summary>
    public async Task<Destino> DestinoAsync(Conversacion conversacion, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(conversacion);
        if (conversacion.Canal == TipoCanal.Web)
        {
            return new(null, Convert.ToHexStringLower(conversacion.TokenSesionHash!));
        }

        var prospecto = await prospectos.ObtenerAsync(conversacion.IdProspecto, cancelacion).ConfigureAwait(false);
        var telefono = prospecto.Telefono
            ?? throw new InvalidOperationException("El prospecto de WhatsApp no tiene teléfono.");
        return new(Convert.ToBase64String(cifrador.Cifrar(telefono)), null);
    }
}

internal static class Errores
{
    public static readonly Error NoEncontrada = Error.NoEncontrado(
        "MS02.CONVERSACION_NO_ENCONTRADA",
        "La conversación no existe."
    );

    public static readonly Error NoDerivada = Error.Conflicto(
        "MS02.CONVERSACION_NO_DERIVADA",
        "La conversación no espera a un asesor."
    );

    public static readonly Error MensajeExistente = Error.Conflicto(
        "MS02.MENSAJE_EXISTENTE",
        "Ese identificador de mensaje ya está en uso."
    );

    public static readonly Error SinColaborador = Error.Prohibido(
        "MS02.SIN_COLABORADOR",
        "El token no identifica a un colaborador."
    );

    public static readonly Error ParametroNoEncontrado = Error.NoEncontrado(
        "MS02.PARAMETRO_NO_ENCONTRADO",
        "La propuesta no existe."
    );

    public static readonly Error ParametroAprobado = Error.Conflicto(
        "MS02.PARAMETRO_YA_APROBADO",
        "La propuesta ya está aprobada."
    );

    public static readonly Error ParametroCambio = Error.Conflicto(
        "MS02.PARAMETRO_CAMBIO",
        "Otra petición cambió el parámetro."
    );

    public static readonly Error Concurrencia = Error.Conflicto(
        "MS02.CONVERSACION_CAMBIO",
        "Otra petición cambió la conversación."
    );
}
