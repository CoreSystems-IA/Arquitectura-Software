using System.Text.RegularExpressions;
using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;

namespace July.Services.Agenda.Features.PublicarAgencia.V1;

public sealed record PublicarAgenciaPeticion(string? Nombre, bool? Activa);

public sealed record PublicarAgenciaComando(string Codigo, string Nombre, bool Activa) : ICommand<AgenciaDto>;

public sealed class PublicarAgenciaValidador : AbstractValidator<PublicarAgenciaPeticion>
{
    public PublicarAgenciaValidador()
    {
        RuleFor(p => p.Nombre)
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Length <= Agencia.LargoNombre)
            .WithMessage($"Es obligatorio, hasta {Agencia.LargoNombre} caracteres.");
        RuleFor(p => p.Activa).NotNull().WithMessage("Es obligatorio.");
    }
}

/// <summary>El administrador crea o cambia una agencia del catálogo.</summary>
public sealed partial class PublicarAgenciaManejador(IAgenciaRepositorio agencias)
    : ICommandHandler<PublicarAgenciaComando, AgenciaDto>
{
    public async Task<Result<AgenciaDto>> HandleAsync(PublicarAgenciaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (!Forma().IsMatch(comando.Codigo))
        {
            return Error.Validacion("MS10.VALIDACION", "El código son hasta 10 letras mayúsculas, números, - o _.");
        }

        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var agencia = await agencias.ObtenerAsync(comando.Codigo, cancelacion).ConfigureAwait(false);
            if (agencia is null)
            {
                agencia = new Agencia(comando.Codigo, comando.Nombre, comando.Activa);
                agencias.Agregar(agencia);
            }
            else
            {
                agencia.Actualizar(comando.Nombre, comando.Activa);
            }

            if (await agencias.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return AgenciaDto.De(agencia);
            }
        }

        return Errores.Cambio;
    }

    [GeneratedRegex(@"^[A-Z0-9_-]{1,10}\z")]
    private static partial Regex Forma();
}
