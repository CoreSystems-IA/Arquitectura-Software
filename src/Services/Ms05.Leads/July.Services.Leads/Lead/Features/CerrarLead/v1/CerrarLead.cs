using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;

namespace July.Services.Leads.Features.CerrarLead.V1;

public sealed record CerrarLeadPeticion(string? Estado, string? Motivo);

public sealed record CerrarLeadComando(Guid IdLead, Guid IdAsesor, EstadoLead Estado, string? Motivo)
    : ICommand<LeadDetalleDto>;

public sealed class CerrarLeadValidador : AbstractValidator<CerrarLeadPeticion>
{
    public static readonly string[] Estados = [ValorCls.De(EstadoLead.Desembolsado), ValorCls.De(EstadoLead.Perdido)];

    public CerrarLeadValidador()
    {
        RuleFor(p => p.Estado).Must(e => Estados.Contains(e)).WithMessage("Debe ser DESEMBOLSADO o PERDIDO.");
        RuleFor(p => p.Motivo)
            .Must(m => !string.IsNullOrWhiteSpace(m))
            .When(p => p.Estado == ValorCls.De(EstadoLead.Perdido))
            .WithMessage("Es obligatorio en PERDIDO.");
        RuleFor(p => p.Motivo)
            .MaximumLength(Lead.LargoMotivo)
            .WithMessage($"Admite hasta {Lead.LargoMotivo} caracteres.");
    }
}

/// <summary>CU-08 flujo 3, pasos 50 a 52. Solo el asesor asignado.</summary>
public sealed class CerrarLeadManejador(ILeadRepositorio repositorio, IEventPublisher publicador, TimeProvider reloj)
    : ICommandHandler<CerrarLeadComando, LeadDetalleDto>
{
    private const int Intentos = 3;

    private static readonly Error YaCerrado = Error.Conflicto(
        "MS05.LEAD_CERRADO",
        "El lead ya está cerrado con otro resultado."
    );

    private static readonly Error NoCerrable = Error.Conflicto(
        "MS05.LEAD_NO_CERRABLE",
        "Solo se cierra un lead en gestión."
    );

    private static readonly Error SinAprobar = Error.Conflicto(
        "MS05.SOLICITUD_NO_APROBADA",
        "El Comité de crédito no ha aprobado la solicitud."
    );

    public async Task<Result<LeadDetalleDto>> HandleAsync(CerrarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var motivo = string.IsNullOrWhiteSpace(comando.Motivo) ? null : comando.Motivo.Trim();
        for (var intento = 0; intento < Intentos; intento++)
        {
            var lead = await repositorio.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);

            // Como en las lecturas: el de otro asesor es «no existe».
            if (lead is null || lead.IdAsesor != comando.IdAsesor)
            {
                return Errores.NoEncontrado;
            }

            if (lead.Cerrado)
            {
                return lead.Estado == comando.Estado && lead.MotivoCierre == motivo
                    ? LeadDetalleDto.De(lead)
                    : YaCerrado;
            }

            if (lead.Estado != EstadoLead.EnGestion)
            {
                return NoCerrable;
            }

            if (comando.Estado == EstadoLead.Desembolsado && !lead.SolicitudAprobada)
            {
                return SinAprobar;
            }

            lead.ActualizarEstado(comando.Estado, motivo);
            await publicador
                .PublishAsync(
                    new LeadCerrado(lead.IdLead, lead.IdConversacion, lead.IdProspecto, comando.IdAsesor, lead.Estado)
                    {
                        OcurridoEn = reloj.GetUtcNow(),
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
            if (await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return LeadDetalleDto.De(lead);
            }
        }

        return Errores.Cambio;
    }
}
