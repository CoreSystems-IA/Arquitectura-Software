using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Dtos.V1;
using July.Services.Prospectos.ValueObjects;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Prospectos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Prospectos.Features.RegistrarIdentidad.V1;

public sealed record IdentidadPeticion(
    string? Nombres = null,
    string? Cedula = null,
    string? Correo = null,
    string? Telefono = null
);

public sealed record RegistrarIdentidadComando(
    Guid IdProspecto,
    string? Nombres = null,
    string? Cedula = null,
    string? Correo = null,
    string? Telefono = null
) : ICommand<ProspectoDto>;

public sealed class IdentidadValidador : AbstractValidator<IdentidadPeticion>
{
    public IdentidadValidador()
    {
        RuleFor(c => c.Nombres)
            .Must(
                (c, _) =>
                    c.Nombres is not null || c.Cedula is not null || c.Correo is not null || c.Telefono is not null
            )
            .WithMessage("Envíe al menos un dato.");
        RuleFor(c => c.Nombres)
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Length <= Formatos.LargoNombres)
            .When(c => c.Nombres is not null)
            .WithMessage($"Debe tener entre 1 y {Formatos.LargoNombres} caracteres.");
        RuleFor(c => c.Cedula).Must(Formatos.EsCedula).When(c => c.Cedula is not null).WithMessage("No es una cédula.");
        RuleFor(c => c.Correo).Must(Formatos.EsCorreo).When(c => c.Correo is not null).WithMessage("No es un correo.");
        RuleFor(c => c.Telefono)
            .Must(Formatos.EsTelefono)
            .When(c => c.Telefono is not null)
            .WithMessage("Use el formato 09 y ocho dígitos.");
    }
}

/// <summary>CU-08 flujo 2, pasos 14 a 19 y 19c.</summary>
public sealed class RegistrarIdentidadManejador(
    IProspectoRepositorio repositorio,
    ISistemaCore core,
    IEventPublisher publicador,
    IOptions<OpcionesSistemaCore> opciones,
    ILogger<RegistrarIdentidadManejador> registro
) : ICommandHandler<RegistrarIdentidadComando, ProspectoDto>
{
    public async Task<Result<ProspectoDto>> HandleAsync(
        RegistrarIdentidadComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var prospecto = await repositorio.ObtenerAsync(comando.IdProspecto, cancelacion).ConfigureAwait(false);
        if (prospecto is null)
        {
            return Errores.NoEncontrado;
        }

        if (!prospecto.ConsentimientoAceptado)
        {
            return Errores.SinConsentimiento;
        }

        if (
            prospecto.Canal == TipoCanal.Whatsapp
            && comando.Telefono is not null
            && comando.Telefono != prospecto.Telefono
        )
        {
            return Errores.TelefonoDelCanal;
        }

        var cedulaNueva = comando.Cedula is not null && comando.Cedula != prospecto.Cedula;
        if (comando.Cedula is not null)
        {
            if (!Formatos.EsCedula(comando.Cedula))
            {
                return Errores.CedulaNoValida;
            }

            var (respondio, valida) = await LlamadaCore
                .IntentarAsync(
                    ct => core.ValidarCedulaAsync(comando.Cedula, ct),
                    opciones.Value.TiempoMaximoRespuesta,
                    registro,
                    cancelacion
                )
                .ConfigureAwait(false);
            if (!respondio)
            {
                return Errores.CoreNoDisponible;
            }

            if (!valida)
            {
                return Errores.CedulaNoValida;
            }
        }

        prospecto.RegistrarIdentidad(comando.Nombres, comando.Cedula, comando.Correo, comando.Telefono);
        if (cedulaNueva)
        {
            await publicador
                .PublishAsync(new IdentidadValidada(prospecto.IdProspecto), cancelacion)
                .ConfigureAwait(false);
        }

        await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false);
        return ProspectoDto.De(prospecto);
    }
}
