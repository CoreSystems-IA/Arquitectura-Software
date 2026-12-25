using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Canales.Contracts;
using July.Services.Canales.Dtos.V1;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Canales.Features.RecibirMensajeWeb.V1;

/// <summary>Devuelve <c>false</c> si el mensaje ya se había recibido.</summary>
public sealed record RecibirMensajeWebComando(string? Token, string IdExterno, string Contenido) : ICommand<bool>;

public sealed class CuerpoMensajeWebValidador : AbstractValidator<CuerpoMensajeWeb>
{
    // La huella (64) y «:» caben con esto en los 128 de mensaje.id_externo (DAT-02).
    private const int LargoIdExterno = 63;
    private const int LargoContenido = 4096;

    public CuerpoMensajeWebValidador()
    {
        RuleFor(c => c.IdExterno)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(LargoIdExterno)
            .WithMessage($"Admite hasta {LargoIdExterno} caracteres.");
        RuleFor(c => c.Contenido)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(LargoContenido)
            .WithMessage($"Admite hasta {LargoContenido} caracteres.");
    }
}

/// <summary>CU-08 flujo 1, pasos 3a a 6a y 5.</summary>
public sealed class RecibirMensajeWebManejador(
    ISesionesWeb sesiones,
    IColaEntrada cola,
    CifradorColumna cifrador,
    ISalidaWeb salida,
    AvisoEspera aviso,
    TimeProvider reloj
) : ICommandHandler<RecibirMensajeWebComando, bool>
{
    private static readonly Error SesionInvalida = Error.NoAutorizado(
        "MS01.SESION_INVALIDA",
        "La sesión no existe o venció."
    );

    public async Task<Result<bool>> HandleAsync(RecibirMensajeWebComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (string.IsNullOrEmpty(comando.Token))
        {
            return SesionInvalida;
        }

        var huella = Huella.De(comando.Token);
        var sesion = await sesiones.LeerAsync(huella, cancelacion).ConfigureAwait(false);
        if (sesion is null)
        {
            return SesionInvalida;
        }

        var nuevo = await cola.EncolarAsync(
                new(
                    Guid.CreateVersion7(),
                    // Con la huella, una sesión no puede anular mensajes de otra.
                    $"{huella}:{comando.IdExterno}",
                    TipoCanal.Web,
                    null,
                    huella,
                    TipoMensaje.Texto,
                    DatosPersonales.Proteger(comando.Contenido, cifrador),
                    [],
                    [],
                    reloj.GetUtcNow(),
                    Campanas.Etiqueta(sesion.PaginaOrigen)
                ),
                cancelacion
            )
            .ConfigureAwait(false);
        if (nuevo)
        {
            await aviso
                .AvisarSiHayEsperaAsync(huella, m => salida.DejarAsync(huella, m, cancelacion), cancelacion)
                .ConfigureAwait(false);
        }

        return nuevo;
    }
}
