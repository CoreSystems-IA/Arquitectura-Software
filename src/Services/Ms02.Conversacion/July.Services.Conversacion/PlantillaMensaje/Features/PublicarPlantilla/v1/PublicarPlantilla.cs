using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Features.PublicarPlantilla.V1;

public sealed record PublicarPlantillaPeticion(
    TipoPlantilla? Tipo,
    string? Clave,
    string? Version,
    string? Texto,
    IReadOnlyList<string>? Opciones,
    string? PlantillaProveedor
);

public sealed record PublicarPlantillaComando(PublicarPlantillaPeticion Peticion, Guid PublicadoPor)
    : ICommand<PlantillaDto>;

public sealed class PublicarPlantillaValidador : AbstractValidator<PublicarPlantillaPeticion>
{
    public PublicarPlantillaValidador()
    {
        RuleFor(p => p.Tipo).NotNull().WithMessage("Es obligatorio.");
        RuleFor(p => p.Version)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(PlantillaMensaje.LargoVersion)
            .WithMessage($"Admite hasta {PlantillaMensaje.LargoVersion} caracteres.");
        RuleFor(p => p.Texto)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(PlantillaMensaje.LargoTexto)
            .WithMessage($"Admite hasta {PlantillaMensaje.LargoTexto} caracteres.");
        RuleFor(p => p.Clave)
            .NotEmpty()
            .WithMessage("Es obligatoria en una pregunta frecuente.")
            .MaximumLength(PlantillaMensaje.LargoClave)
            .WithMessage($"Admite hasta {PlantillaMensaje.LargoClave} caracteres.")
            .When(p => p.Tipo == TipoPlantilla.PreguntaFrecuente);
        RuleFor(p => p.Clave)
            .Empty()
            .WithMessage("Solo las preguntas frecuentes llevan clave.")
            .When(p => p.Tipo != TipoPlantilla.PreguntaFrecuente);
        RuleForEach(p => p.Opciones)
            .NotEmpty()
            .WithMessage("No admite opciones vacías.")
            .MaximumLength(PlantillaMensaje.LargoOpcion)
            .WithMessage($"Cada opción admite hasta {PlantillaMensaje.LargoOpcion} caracteres.");
        // Un aviso con variables cambiaría de texto sin cambiar de versión, y las opciones salen sin componer.
        RuleFor(p => p.Texto)
            .Must(t => PlantillaMensaje.VariablesDe(t!).Count == 0)
            .WithMessage("El aviso de privacidad no admite variables.")
            .When(p => p.Tipo == TipoPlantilla.AvisoPrivacidad && p.Texto is not null);
        RuleForEach(p => p.Opciones)
            .Must(o => o is null || PlantillaMensaje.VariablesDe(o).Count == 0)
            .WithMessage("Las opciones no admiten variables.");
        RuleFor(p => p.PlantillaProveedor)
            .NotEmpty()
            .WithMessage("Es obligatoria para este tipo.")
            .When(p => p.Tipo is { } tipo && PlantillaMensaje.ExigeProveedor(tipo));
        RuleFor(p => p.PlantillaProveedor)
            .MaximumLength(PlantillaMensaje.LargoProveedor)
            .WithMessage($"Admite hasta {PlantillaMensaje.LargoProveedor} caracteres.");
    }
}

/// <summary>El Administrador publica una versión: la anterior deja de estar vigente.</summary>
public sealed class PublicarPlantillaManejador(IPlantillaRepositorio plantillas, TimeProvider reloj)
    : ICommandHandler<PublicarPlantillaComando, PlantillaDto>
{
    public async Task<Result<PlantillaDto>> HandleAsync(PublicarPlantillaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.PublicadoPor == Guid.Empty)
        {
            return Errores.SinColaborador;
        }

        var p = comando.Peticion;
        var plantilla = PlantillaMensaje.Publicar(
            p.Tipo!.Value,
            p.Clave,
            p.Version!,
            p.Texto!,
            p.Opciones ?? [],
            p.PlantillaProveedor,
            comando.PublicadoPor,
            reloj.GetUtcNow()
        );
        return await plantillas.PublicarAsync(plantilla, cancelacion).ConfigureAwait(false)
            ? PlantillaDto.De(plantilla)
            : Error.Conflicto("MS02.VERSION_EXISTENTE", "Esa versión ya existe o se publicó otra a la vez.");
    }
}
