using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;

namespace July.Services.Asignacion.Features.PublicarRegla.V1;

public sealed record PublicarReglaPeticion(Guid? IdRegla, IReadOnlyDictionary<string, string>? Parametros);

public sealed record PublicarReglaComando(PublicarReglaPeticion Peticion, Guid PublicadoPor) : ICommand<ReglaDto>;

public sealed class PublicarReglaValidador : AbstractValidator<PublicarReglaPeticion>
{
    public PublicarReglaValidador()
    {
        RuleFor(p => p.IdRegla).Must(id => id is { } v && v != Guid.Empty).WithMessage("Es obligatorio.");
        RuleFor(p => p.Parametros)
            .Must(ReglaNegocio.Valida)
            .WithMessage("Lleva cargaMaxima (1 a 100) y plazoAtencion en minutos (1 a 10080).");
    }
}

/// <summary>
/// El Jefe comercial publica una versión: la anterior deja de estar vigente. No mueve los leads ya
/// asignados.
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
            return Error.Prohibido("MS12.SIN_COLABORADOR", "El token no identifica a un colaborador.");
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
                    : Error.Conflicto("MS12.REGLA_EXISTENTE", "Ese identificador ya publicó otras reglas.");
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

        return Error.Conflicto("MS12.REGLA_CAMBIO", "Otra publicación se adelantó; vuelva a intentarlo.");
    }
}
