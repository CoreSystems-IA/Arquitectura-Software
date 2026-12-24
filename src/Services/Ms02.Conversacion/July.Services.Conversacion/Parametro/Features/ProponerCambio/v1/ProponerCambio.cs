using System.Globalization;
using System.Text.RegularExpressions;
using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Conversaciones.Features.ProponerCambio.V1;

public sealed record ProponerCambioPeticion(Guid? IdParametro, string? Clave, string? Valor);

public sealed record ProponerCambioComando(ProponerCambioPeticion Peticion, Guid PublicadoPor) : ICommand<ParametroDto>;

/// <summary>Las tasas (<c>tasa…</c>) son el porcentaje anual que lee el prospecto.</summary>
public sealed partial class ProponerCambioValidador : AbstractValidator<ProponerCambioPeticion>
{
    // Otras plantillas los usan como datos del momento.
    private static readonly string[] Reservadas = ["nombre", "fechaCita", "agencia", "documentos"];

    public ProponerCambioValidador()
    {
        // NotEmpty deja pasar Guid.Empty en un Guid?.
        RuleFor(p => p.IdParametro).Must(id => id is { } valor && valor != Guid.Empty).WithMessage("Es obligatorio.");
        RuleFor(p => p.Clave)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(Parametro.LargoClave)
            .WithMessage($"Admite hasta {Parametro.LargoClave} caracteres.")
            .Must(c => FormaClave().IsMatch(c!))
            .WithMessage("Solo letras y dígitos, empezando por minúscula.")
            .Must(c => !Reservadas.Contains(c))
            .WithMessage("Es un nombre reservado.");
        RuleFor(p => p.Valor)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(Parametro.LargoValor)
            .WithMessage($"Admite hasta {Parametro.LargoValor} caracteres.")
            .Must(v => v!.IndexOfAny(['{', '}']) < 0)
            .WithMessage("No admite llaves.");
        RuleFor(p => p.Valor)
            .Must(v => EsTasa(v!))
            .WithMessage("Una tasa es un porcentaje anual mayor que 0 y menor que 100, con hasta 2 decimales: 15.60.")
            .When(p => p.Valor is not null && p.Clave?.StartsWith("tasa", StringComparison.Ordinal) == true);
    }

    private static bool EsTasa(string valor) =>
        FormaTasa().IsMatch(valor) && decimal.Parse(valor, CultureInfo.InvariantCulture) > 0;

    [GeneratedRegex(@"^[a-z][A-Za-z0-9]*\z")]
    private static partial Regex FormaClave();

    [GeneratedRegex(@"^[0-9]{1,2}(\.[0-9]{1,2})?\z")]
    private static partial Regex FormaTasa();
}

/// <summary><c>proponerCambio(clave, valor)</c> (CU-08 flujo 2, pasos 5p a 8p).</summary>
public sealed class ProponerCambioManejador(
    IParametroRepositorio parametros,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<ProponerCambioComando, ParametroDto>
{
    private const int Intentos = 3;

    public async Task<Result<ParametroDto>> HandleAsync(ProponerCambioComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.PublicadoPor == Guid.Empty)
        {
            return Errores.SinColaborador;
        }

        var (id, clave, valor) = (
            comando.Peticion.IdParametro!.Value,
            comando.Peticion.Clave!,
            comando.Peticion.Valor!
        );

        // Otra propuesta simultánea puede tomar la misma versión: se vuelve a leer.
        for (var intento = 0; intento < Intentos; intento++)
        {
            if (await parametros.ObtenerAsync(id, cancelacion).ConfigureAwait(false) is { } previo)
            {
                return previo.Clave == clave && previo.Valor == valor && previo.PublicadoPor == comando.PublicadoPor
                    ? ParametroDto.De(previo)
                    : Error.Conflicto("MS02.PARAMETRO_EXISTENTE", "Ese identificador ya está en uso.");
            }

            var versiones = await parametros.VersionesAsync(clave, cancelacion).ConfigureAwait(false);
            var parametro = Parametro.Proponer(
                id,
                clave,
                valor,
                Parametro.SiguienteVersion(versiones),
                comando.PublicadoPor,
                reloj.GetUtcNow()
            );
            await publicador
                .PublishAsync(
                    new EnviarAviso
                    {
                        RolDestino = RolColaborador.ProductosCredito,
                        Contenido = $"Aprobación pendiente: {clave} = «{valor}». Propuesta {id}.",
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await parametros.ProponerAsync(parametro, cancelacion).ConfigureAwait(false))
            {
                return ParametroDto.De(parametro);
            }
        }

        return Errores.ParametroCambio;
    }
}
