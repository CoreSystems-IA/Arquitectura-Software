using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Dtos.V1;
using July.Services.Prospectos.ValueObjects;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using July.Services.Shared.Prospectos;

namespace July.Services.Prospectos.Features.RegistrarConsentimiento.V1;

public sealed record ConsentimientoPeticion(bool? Aceptado, string? VersionAviso);

public sealed record RegistrarConsentimientoComando(Guid IdProspecto, bool Aceptado, string VersionAviso)
    : ICommand<ProspectoDto>;

public sealed class ConsentimientoValidador : AbstractValidator<ConsentimientoPeticion>
{
    public ConsentimientoValidador()
    {
        RuleFor(c => c.Aceptado).NotNull().WithMessage("Es obligatorio.");
        RuleFor(c => c.VersionAviso).NotEmpty().WithMessage("Es obligatorio.");
        RuleFor(c => c.VersionAviso)
            .MaximumLength(Formatos.LargoVersionAviso)
            .WithMessage($"Admite hasta {Formatos.LargoVersionAviso} caracteres.");
    }
}

/// <summary>CU-08 flujo 1, pasos 20, 20e, 36k y 38k.</summary>
public sealed class RegistrarConsentimientoManejador(IProspectoRepositorio repositorio, IEventPublisher publicador)
    : ICommandHandler<RegistrarConsentimientoComando, ProspectoDto>
{
    public async Task<Result<ProspectoDto>> HandleAsync(
        RegistrarConsentimientoComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var prospecto = await repositorio.ObtenerAsync(comando.IdProspecto, cancelacion).ConfigureAwait(false);
        if (prospecto is null)
        {
            return Errores.NoEncontrado;
        }

        var antes = (Aceptado: prospecto.ConsentimientoAceptado, Version: prospecto.VersionAviso);
        prospecto.RegistrarConsentimiento(comando.Aceptado, comando.VersionAviso);
        if (antes == (comando.Aceptado, comando.VersionAviso))
        {
            return ProspectoDto.De(prospecto);
        }

        if (comando.Aceptado)
        {
            await publicador
                .PublishAsync(
                    new ConsentimientoAceptado(prospecto.IdProspecto, comando.VersionAviso, prospecto.Canal),
                    cancelacion
                )
                .ConfigureAwait(false);
        }
        else if (antes.Aceptado)
        {
            // El rechazo inicial (20e) no publica: ningún documento define un evento para él.
            await publicador
                .PublishAsync(
                    new ConsentimientoRetirado(prospecto.IdProspecto, comando.VersionAviso, prospecto.Canal),
                    cancelacion
                )
                .ConfigureAwait(false);
            await publicador
                .PublishAsync(
                    new EnviarAviso
                    {
                        RolDestino = RolColaborador.ProteccionDatos,
                        Contenido = $"Retiro del consentimiento del prospecto {prospecto.IdProspecto}.",
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false);
        return ProspectoDto.De(prospecto);
    }
}
