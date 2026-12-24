using System.Globalization;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Models;
using July.Services.Shared.Catalogo;
using July.Services.Shared.Conversaciones;

namespace July.Services.Catalogo.Features.AplicarTasa.V1;

/// <summary>Devuelve <c>false</c> si el valor no es una tasa o es anterior a la guardada.</summary>
public sealed record AplicarTasaComando(ValorPublicado Valor) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 2: el parámetro <c>tasa&lt;Línea&gt;</c> publica una versión de la línea. No guarda: el
/// consumidor guarda la tasa, la versión, el outbox y el inbox en una sola transacción.
/// </summary>
public sealed class AplicarTasaManejador(ILineaRepositorio lineas, IEventPublisher publicador, TimeProvider reloj)
    : ICommandHandler<AplicarTasaComando, bool>
{
    private const string Prefijo = "tasa";

    public async Task<Result<bool>> HandleAsync(AplicarTasaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var valor = comando.Valor;
        if (valor.Clave.Length <= Prefijo.Length || !valor.Clave.StartsWith(Prefijo, StringComparison.Ordinal))
        {
            return false;
        }

        // Llega como porcentaje anual («15.60»).
        if (
            !decimal.TryParse(
                valor.Valor,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var porcentaje
            )
            || porcentaje >= 100
        )
        {
            return Error.Validacion("MS08.TASA_NO_VALIDA", "El valor publicado no es una tasa.");
        }

        var fraccion = Math.Round(porcentaje / 100, 4, MidpointRounding.AwayFromZero);
        var clave = LineaTasa.Normalizar(valor.Clave[Prefijo.Length..]);
        var tasa = await lineas.TasaAsync(clave, cancelacion).ConfigureAwait(false);
        if (tasa is null)
        {
            lineas.Agregar(LineaTasa.Registrar(clave, fraccion, valor.AprobadoPor, valor.OcurridoEn));
        }
        else if (!tasa.Actualizar(fraccion, valor.AprobadoPor, valor.OcurridoEn))
        {
            return false;
        }

        var codigos = await lineas.CodigosAsync(cancelacion).ConfigureAwait(false);
        var codigo = codigos.SingleOrDefault(c => LineaTasa.Normalizar(c) == clave);
        var vigente = codigo is null
            ? null
            : await lineas.BuscarVigenteAsync(codigo, cancelacion).ConfigureAwait(false);
        if (vigente is null || vigente.Tasa == fraccion)
        {
            return true;
        }

        var anteriores = await lineas.ContarVersionesAsync(vigente.Codigo, cancelacion).ConfigureAwait(false);
        var nueva = vigente.ConTasa(
            Guid.CreateVersion7(),
            $"v{anteriores + 1}",
            fraccion,
            valor.AprobadoPor,
            reloj.GetUtcNow()
        );
        vigente.Retirar();
        lineas.Agregar(nueva);
        await publicador
            .PublishAsync(
                new CatalogoPublicado(nueva.Codigo, nueva.IdLineaVersion, nueva.Version, fraccion),
                cancelacion
            )
            .ConfigureAwait(false);
        return true;
    }
}
