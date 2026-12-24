using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Dtos.V1;
using July.Services.Precalificaciones.Models;

namespace July.Services.Precalificaciones.Features.PublicarRegla.V1;

public sealed record PublicarReglaPeticion(
    Guid? IdRegla,
    decimal? PorcentajeMaximoCuota,
    int? EdadMinima,
    int? EdadMaxima,
    decimal? UmbralRevision
);

public sealed record PublicarReglaComando(PublicarReglaPeticion Peticion, Guid PublicadoPor) : ICommand<ReglaDto>;

public sealed class PublicarReglaValidador : AbstractValidator<PublicarReglaPeticion>
{
    private const string Fraccion = "Es una fracción mayor que 0 y hasta 1.";

    public PublicarReglaValidador()
    {
        RuleFor(p => p.IdRegla).Must(id => id is { } v && v != Guid.Empty).WithMessage("Es obligatorio.");
        RuleFor(p => p.PorcentajeMaximoCuota).Must(v => v is > 0 and <= 1).WithMessage(Fraccion);
        RuleFor(p => p.UmbralRevision).Must(v => v is > 0 and <= 1).WithMessage(Fraccion);
        RuleFor(p => p.EdadMinima).Must(e => e is >= 18 and <= 120).WithMessage("Entre 18 y 120.");
        RuleFor(p => p.EdadMaxima)
            .Must((p, e) => e is >= 18 and <= 120 && !(e < p.EdadMinima))
            .WithMessage("Entre 18 y 120, no menor que la mínima.");
    }
}

/// <summary>El Comité de crédito publica una versión: la anterior deja de estar vigente.</summary>
public sealed class PublicarReglaManejador(IReglaRepositorio reglas, TimeProvider reloj)
    : ICommandHandler<PublicarReglaComando, ReglaDto>
{
    public async Task<Result<ReglaDto>> HandleAsync(PublicarReglaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.PublicadoPor == Guid.Empty)
        {
            return Error.Prohibido("MS09.SIN_COLABORADOR", "El token no identifica a un colaborador.");
        }

        var p = comando.Peticion;
        var (id, porcentaje, minima, maxima, umbral) = (
            p.IdRegla!.Value,
            p.PorcentajeMaximoCuota!.Value,
            p.EdadMinima!.Value,
            p.EdadMaxima!.Value,
            p.UmbralRevision!.Value
        );
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            if (await reglas.ObtenerAsync(id, cancelacion).ConfigureAwait(false) is { } previa)
            {
                var igual =
                    (previa.PorcentajeMaximoCuota, previa.EdadMinima, previa.EdadMaxima, previa.UmbralRevision)
                        == (porcentaje, minima, maxima, umbral)
                    && previa.PublicadoPor == comando.PublicadoPor;
                return igual ? ReglaDto.De(previa) : Errores.ReglaExistente;
            }

            var anteriores = await reglas.ContarAsync(cancelacion).ConfigureAwait(false);
            (await reglas.VigenteAsync(cancelacion).ConfigureAwait(false))?.Retirar();
            var nueva = ReglaNegocio.Publicar(
                id,
                $"v{anteriores + 1}",
                porcentaje,
                minima,
                maxima,
                umbral,
                comando.PublicadoPor,
                reloj.GetUtcNow()
            );
            reglas.Agregar(nueva);
            if (await reglas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ReglaDto.De(nueva);
            }
        }

        return Errores.ReglaCambio;
    }
}
