using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Dtos.V1;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.ValueObjects;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Prospectos.Features.CrearProspecto.V1;

/// <summary>El identificador lo elige quien llama: reintentar no duplica.</summary>
public sealed record CrearProspectoComando(Guid IdProspecto, TipoCanal? Canal, string? Telefono = null)
    : ICommand<ProspectoDto>;

public sealed class CrearProspectoValidador : AbstractValidator<CrearProspectoComando>
{
    public CrearProspectoValidador()
    {
        RuleFor(c => c.IdProspecto).NotEmpty().WithMessage("Es obligatorio.");
        RuleFor(c => c.Canal).NotNull().WithMessage("Es obligatorio.");
        RuleFor(c => c.Telefono)
            .Must(Formatos.EsTelefono)
            .When(c => c.Canal == TipoCanal.Whatsapp)
            .WithMessage("Es obligatorio en WhatsApp, con el formato 09 y ocho dígitos.");
        RuleFor(c => c.Telefono)
            .Null()
            .When(c => c.Canal == TipoCanal.Web)
            .WithMessage("En la web el teléfono se registra con la identidad.");
    }
}

/// <summary>CU-08 flujo 1, paso 5: el primer mensaje crea el prospecto de la conversación.</summary>
public sealed class CrearProspectoManejador(IProspectoRepositorio repositorio)
    : ICommandHandler<CrearProspectoComando, ProspectoDto>
{
    public async Task<Result<ProspectoDto>> HandleAsync(CrearProspectoComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var canal = comando.Canal!.Value;
        var prospecto = await repositorio.ObtenerAsync(comando.IdProspecto, cancelacion).ConfigureAwait(false);

        // Solo por WhatsApp: el número lo acredita el canal. Uno escrito en la web entregaría datos de otra persona.
        if (prospecto is null && canal == TipoCanal.Whatsapp)
        {
            prospecto = await repositorio
                .BuscarPorTelefonoWhatsappAsync(comando.Telefono!, cancelacion)
                .ConfigureAwait(false);
        }

        if (prospecto is null)
        {
            prospecto = Prospecto.Crear(comando.IdProspecto, canal, comando.Telefono);
            if (!await repositorio.CrearAsync(prospecto, cancelacion).ConfigureAwait(false))
            {
                prospecto = await repositorio.ObtenerAsync(comando.IdProspecto, cancelacion).ConfigureAwait(false)
                    ?? throw new InvalidOperationException("El alta chocó, pero el prospecto no existe.");
            }
        }

        return ProspectoDto.De(prospecto);
    }
}
