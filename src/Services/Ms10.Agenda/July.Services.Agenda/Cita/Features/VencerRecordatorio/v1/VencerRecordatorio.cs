using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Shared.Agenda;

namespace July.Services.Agenda.Features.VencerRecordatorio.V1;

public sealed class OpcionesAgenda
{
    public const string Seccion = "Agenda";

    /// <summary>Cuánto se espera la respuesta al recordatorio.</summary>
    public TimeSpan PlazoRespuesta { get; set; } = TimeSpan.FromHours(24);
}

/// <summary>Devuelve <c>true</c> si publicó un aviso.</summary>
public sealed record VencerRecordatorioComando(Guid IdCita) : ICommand<bool>;

/// <summary>
/// El evento sale en la misma transacción que la fecha siguiente: entre dos réplicas, o contra una confirmación,
/// solo gana una escritura y cada aviso sale una vez.
/// </summary>
public sealed class VencerRecordatorioManejador(
    ICitaRepositorio citas,
    IEventPublisher publicador,
    TimeProvider reloj,
    Microsoft.Extensions.Options.IOptions<OpcionesAgenda> opciones
) : ICommandHandler<VencerRecordatorioComando, bool>
{
    public async Task<Result<bool>> HandleAsync(VencerRecordatorioComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var cita = await citas.ObtenerAsync(comando.IdCita, cancelacion).ConfigureAwait(false);
        if (cita is null)
        {
            return false;
        }

        var version = cita.Version;
        var ahora = reloj.GetUtcNow();
        var sinRespuesta = cita.Vencer(ahora, opciones.Value.PlazoRespuesta);
        if (cita.Version == version)
        {
            return false;
        }

        if (sinRespuesta is { } vencido)
        {
            IntegrationEvent evento = vencido
                ? new RecordatorioSinRespuesta(cita.IdCita, cita.IdLead, cita.Agencia, cita.FechaHora)
                {
                    OcurridoEn = ahora,
                }
                : new RecordatorioVencido(cita.IdCita, cita.IdLead, cita.Agencia, cita.FechaHora)
                {
                    OcurridoEn = ahora,
                };
            await publicador.PublishAsync(evento, cancelacion).ConfigureAwait(false);
        }

        // Si otro escribió antes, la siguiente vuelta lo relee.
        return await citas.GuardarAsync(cancelacion).ConfigureAwait(false) && sinRespuesta is not null;
    }
}
