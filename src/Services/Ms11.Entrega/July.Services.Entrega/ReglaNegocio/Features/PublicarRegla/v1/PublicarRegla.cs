using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Dtos.V1;
using July.Services.Entrega.Models;

namespace July.Services.Entrega.Features.PublicarRegla.V1;

public sealed record PublicarReglaPeticion(Guid? IdRegla, IReadOnlyDictionary<string, string>? Parametros);

public sealed record PublicarReglaComando(PublicarReglaPeticion Peticion, Guid PublicadoPor) : ICommand<ReglaDto>;

public sealed class PublicarReglaValidador : AbstractValidator<PublicarReglaPeticion>
{
    public PublicarReglaValidador()
    {
        RuleFor(p => p.IdRegla).Must(id => id is { } v && v != Guid.Empty).WithMessage("Es obligatorio.");
        RuleFor(p => p.Parametros)
            .Must(ReglaNegocio.Valida)
            .WithMessage(
                "Lleva caliente, tibio y maxReactivaciones (0 a 10). Una condición es una lista por comas de APTO, "
                    + "NO_APTO o A_REVISAR, cada uno con +CITA opcional."
            );
    }
}

/// <summary>
/// El Jefe comercial publica una versión: la anterior deja de estar vigente. No recalcula los leads ya
/// priorizados.
/// </summary>
public sealed class PublicarReglaManejador(IReglaRepositorio reglas, TimeProvider reloj)
    : ICommandHandler<PublicarReglaComando, ReglaDto>
{
    private const int Intentos = 3;

    public async Task<Result<ReglaDto>> HandleAsync(PublicarReglaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.PublicadoPor == Guid.Empty)
        {
            return Error.Prohibido("MS11.SIN_COLABORADOR", "El token no identifica a un colaborador.");
        }

        var (id, parametros) = (comando.Peticion.IdRegla!.Value, comando.Peticion.Parametros!);
        for (var intento = 0; intento < Intentos; intento++)
        {
            if (await reglas.ObtenerAsync(id, cancelacion).ConfigureAwait(false) is { } previa)
            {
                var igual =
                    previa.PublicadoPor == comando.PublicadoPor
                    && previa.Parametros.Count == parametros.Count
                    && previa.Parametros.All(p => parametros.GetValueOrDefault(p.Key) == p.Value);
                return igual
                    ? ReglaDto.De(previa)
                    : Error.Conflicto("MS11.REGLA_EXISTENTE", "Ese identificador ya publicó otros criterios.");
            }

            var anteriores = await reglas.ContarAsync(cancelacion).ConfigureAwait(false);
            (await reglas.VigenteAsync(cancelacion).ConfigureAwait(false))?.Retirar();
            var nueva = ReglaNegocio.Publicar(
                id,
                $"v{anteriores + 1}",
                parametros,
                comando.PublicadoPor,
                reloj.GetUtcNow()
            );
            reglas.Agregar(nueva);
            if (await reglas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ReglaDto.De(nueva);
            }
        }

        return Error.Conflicto("MS11.REGLA_CAMBIO", "Otra publicación se adelantó; vuelva a intentarlo.");
    }
}
