using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Asignacion.Features.RegistrarColaborador.V1;

public sealed record RegistrarColaboradorPeticion(
    string? Nombre,
    RolColaborador? Rol,
    string? Agencia,
    string? Correo,
    IReadOnlyList<string>? Lineas
);

public sealed record RegistrarColaboradorComando(Guid IdColaborador, RegistrarColaboradorPeticion Peticion)
    : ICommand<ColaboradorDto>;

public sealed class RegistrarColaboradorValidador : AbstractValidator<RegistrarColaboradorPeticion>
{
    public RegistrarColaboradorValidador()
    {
        RuleFor(p => p.Nombre).NotEmpty().MaximumLength(Models.Colaborador.LargoNombre);
        RuleFor(p => p.Rol).NotNull().IsInEnum();
        RuleFor(p => p.Correo).NotEmpty().EmailAddress().MaximumLength(Models.Colaborador.LargoCorreo);
        RuleFor(p => p.Agencia).MaximumLength(Models.Colaborador.LargoAgencia);
        RuleFor(p => p.Agencia)
            .NotEmpty()
            .When(p => p.Rol is { } rol && Models.Colaborador.ExigeAgencia(rol))
            .WithMessage("Es obligatoria para asesores y personal de agencia.");
        RuleFor(p => p.Lineas).NotEmpty().When(p => p.Rol == RolColaborador.Asesor);
        RuleFor(p => p.Lineas)
            .Empty()
            .When(p => p.Rol != RolColaborador.Asesor)
            .WithMessage("Solo un asesor tiene líneas.");
        RuleForEach(p => p.Lineas).NotEmpty().MaximumLength(AsesorComercial.LargoLinea);
    }
}

/// <summary>Alta o cambio de un perfil. Repetir la petición no cambia nada visible.</summary>
public sealed class RegistrarColaboradorManejador(IColaboradorRepositorio colaboradores, CifradorColumna cifrador)
    : ICommandHandler<RegistrarColaboradorComando, ColaboradorDto>
{
    private const int Intentos = 3;

    public async Task<Result<ColaboradorDto>> HandleAsync(
        RegistrarColaboradorComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var (id, p) = (comando.IdColaborador, comando.Peticion);
        if (id == Guid.Empty)
        {
            return Error.Validacion("MS12.VALIDACION", "El identificador es obligatorio.");
        }

        var rol = p.Rol!.Value;
        var indice = cifrador.Indice(p.Correo!);
        for (var intento = 0; intento < Intentos; intento++)
        {
            var colaborador = await colaboradores.ObtenerAsync(id, cancelacion).ConfigureAwait(false);
            if (colaborador is not null && !colaborador.Admite(rol))
            {
                return Error.Conflicto("MS12.ROL_DE_ASESOR", "Un asesor no cambia a otro rol, ni al revés.");
            }

            if (await colaboradores.CorreoEnUsoAsync(indice, id, cancelacion).ConfigureAwait(false))
            {
                return Error.Conflicto("MS12.CORREO_EN_USO", "Ese correo ya es de otro colaborador.");
            }

            var nuevo = colaborador is null;
            colaborador ??= rol == RolColaborador.Asesor ? new AsesorComercial(id) : new Models.Colaborador(id, rol);
            colaborador.Actualizar(p.Nombre!, rol, p.Agencia, p.Correo!, indice);
            (colaborador as AsesorComercial)?.AtenderLineas(p.Lineas!);
            if (nuevo)
            {
                colaboradores.Agregar(colaborador);
            }

            if (await colaboradores.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ColaboradorDto.De(colaborador);
            }
        }

        return Error.Conflicto("MS12.COLABORADOR_CAMBIO", "Otro cambio se adelantó; vuelva a intentarlo.");
    }
}
