using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Dtos.V1;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Prospectos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Prospectos.Features.ConsultarSocio.V1;

public sealed record ConsultarSocioComando(Guid IdProspecto) : ICommand<SocioDto>;

/// <summary>CU-08 flujo 1, pasos 30, 31, 31i y 30j.</summary>
public sealed class ConsultarSocioManejador(
    IProspectoRepositorio repositorio,
    ISistemaCore core,
    IEventPublisher publicador,
    IOptions<OpcionesSistemaCore> opciones,
    ILogger<ConsultarSocioManejador> registro
) : ICommandHandler<ConsultarSocioComando, SocioDto>
{
    private static readonly SocioDto PorVerificar = new(CondicionSocio.PorVerificar, null);

    public async Task<Result<SocioDto>> HandleAsync(ConsultarSocioComando comando, CancellationToken cancelacion)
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

        // A10: sin cédula ni teléfono no hay con qué preguntar.
        if (prospecto.Cedula is null && prospecto.Telefono is null)
        {
            return PorVerificar;
        }

        var antes = prospecto.CondicionSocio;
        var (respondio, condicion) = await LlamadaCore
            .IntentarAsync(
                ct => core.ConsultarSocioAsync(prospecto, ct),
                opciones.Value.TiempoMaximoRespuesta,
                registro,
                cancelacion
            )
            .ConfigureAwait(false);
        if (!respondio)
        {
            return PorVerificar;
        }

        if (condicion == CondicionSocio.Socio && antes != CondicionSocio.Socio)
        {
            await publicador
                .PublishAsync(
                    new SocioReconocido(prospecto.IdProspecto, condicion, prospecto.FechaIngresoSocio),
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        await repositorio.GuardarAsync(cancelacion).ConfigureAwait(false);
        return new SocioDto(condicion, prospecto.FechaIngresoSocio);
    }
}
