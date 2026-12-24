using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Models;
using July.Services.Shared.Leads;

namespace July.Services.Leads.Features.RegistrarLead.V1;

public sealed record RegistrarLeadComando(Guid IdProspecto, Guid IdConversacion, string? Linea, string? Necesidad)
    : ICommand<LeadDto>;

public sealed class RegistrarLeadValidador : AbstractValidator<RegistrarLeadComando>
{
    public RegistrarLeadValidador()
    {
        RuleFor(c => c.IdProspecto).NotEmpty().WithMessage("Es obligatorio.");
        RuleFor(c => c.IdConversacion).NotEmpty().WithMessage("Es obligatorio.");
        RuleFor(c => c.Linea)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(Lead.LargoLinea)
            .WithMessage($"Admite hasta {Lead.LargoLinea} caracteres.");
        RuleFor(c => c.Necesidad)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(Lead.LargoNecesidad)
            .WithMessage($"Admite hasta {Lead.LargoNecesidad} caracteres.");
    }
}

/// <summary>CU-08 flujo 1, pasos 32, 33 y 30j: un lead por conversación.</summary>
public sealed class RegistrarLeadManejador(ILeadRepositorio repositorio, IEventPublisher publicador)
    : ICommandHandler<RegistrarLeadComando, LeadDto>
{
    private const int Intentos = 3;

    private static readonly Error DeOtroProspecto = Error.Conflicto(
        "MS05.CONVERSACION_DE_OTRO_PROSPECTO",
        "La conversación ya tiene un lead de otro prospecto."
    );

    public async Task<Result<LeadDto>> HandleAsync(RegistrarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);

        // Se repite si al guardar chocan otra petición de la misma conversación o el número de seguimiento.
        for (var intento = 0; intento < Intentos; intento++)
        {
            var existente = await repositorio
                .BuscarPorConversacionAsync(comando.IdConversacion, cancelacion)
                .ConfigureAwait(false);
            if (existente is not null)
            {
                return existente.IdProspecto == comando.IdProspecto ? LeadDto.De(existente) : DeOtroProspecto;
            }

            var lead = Lead.Registrar(comando.IdProspecto, comando.IdConversacion, comando.Linea!, comando.Necesidad!);
            repositorio.Agregar(lead);
            await publicador
                .PublishAsync(
                    new LeadRegistrado(
                        lead.IdLead,
                        lead.IdProspecto,
                        lead.IdConversacion,
                        lead.LineaCodigo,
                        lead.Estado
                    ),
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return LeadDto.De(lead);
            }
        }

        throw new InvalidOperationException("No se pudo registrar el lead: restricción única repetida.");
    }
}
