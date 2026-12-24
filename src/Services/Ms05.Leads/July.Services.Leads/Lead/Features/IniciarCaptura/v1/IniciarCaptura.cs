using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Leads.Contracts;
using July.Services.Leads.Dtos.V1;

namespace July.Services.Leads.Features.IniciarCaptura.V1;

public sealed record IniciarCapturaComando(Guid IdLead) : ICommand<LeadDto>;

/// <summary>CU-08 flujo 2, paso 2. Repetir, o ir más adelante, no cambia nada.</summary>
public sealed class IniciarCapturaManejador(ILeadRepositorio repositorio)
    : ICommandHandler<IniciarCapturaComando, LeadDto>
{
    private const int Intentos = 3;

    public async Task<Result<LeadDto>> HandleAsync(IniciarCapturaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        for (var intento = 0; intento < Intentos; intento++)
        {
            var lead = await repositorio.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            if (lead is null)
            {
                return Errores.NoEncontrado;
            }

            if (!lead.IniciarCaptura() || await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return LeadDto.De(lead);
            }
        }

        return Errores.Cambio;
    }
}
