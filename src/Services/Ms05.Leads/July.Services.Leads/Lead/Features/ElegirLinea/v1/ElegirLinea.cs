using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Models;
using Microsoft.Extensions.Logging;

namespace July.Services.Leads.Features.ElegirLinea.V1;

public sealed record ElegirLineaPeticion(string? Linea);

public sealed record ElegirLineaComando(Guid IdLead, string Linea) : ICommand<LeadDto>;

public sealed class ElegirLineaValidador : AbstractValidator<ElegirLineaPeticion>
{
    public ElegirLineaValidador()
    {
        RuleFor(p => p.Linea)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(Lead.LargoLinea)
            .WithMessage($"Admite hasta {Lead.LargoLinea} caracteres.");
    }
}

/// <summary>CU-08 flujo 2, pasos 58, 59 y A8.</summary>
public sealed partial class ElegirLineaManejador(
    ILeadRepositorio repositorio,
    ICatalogoLineas catalogo,
    ILogger<ElegirLineaManejador> registro
) : ICommandHandler<ElegirLineaComando, LeadDto>
{
    private const int Intentos = 3;

    private static readonly Error NoEditable = Error.Conflicto(
        "MS05.LEAD_NO_EDITABLE",
        "El lead ya no admite cambiar de línea."
    );

    private static readonly Error LineaNoVigente = Error.Conflicto(
        "MS05.LINEA_NO_VIGENTE",
        "La línea de crédito no está vigente."
    );

    private static readonly Error SinCatalogo = Error.NoDisponible(
        "MS05.CATALOGO_NO_DISPONIBLE",
        "El catálogo de líneas no respondió."
    );

    public async Task<Result<LeadDto>> HandleAsync(ElegirLineaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Intentos; intento++)
        {
            var lead = await repositorio.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            if (lead is null)
            {
                return Errores.NoEncontrado;
            }

            if (!lead.AdmiteLinea)
            {
                return NoEditable;
            }

            try
            {
                if (!await catalogo.VigenteAsync(comando.Linea, cancelacion).ConfigureAwait(false))
                {
                    return LineaNoVigente;
                }
            }
            catch (Exception ex) when (!cancelacion.IsCancellationRequested)
            {
                Fallo(registro, ex.GetType().Name);
                return SinCatalogo;
            }

            lead.ElegirLinea(comando.Linea);
            if (await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return LeadDto.De(lead);
            }
        }

        return Errores.Cambio;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "MS-08 no respondió ({Tipo}).")]
    private static partial void Fallo(ILogger registro, string tipo);
}
