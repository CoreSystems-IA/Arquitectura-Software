using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Models;
using July.Services.Shared.Leads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Agenda.Features.CerrarLead.V1;

public sealed record CerrarLeadComando(LeadCerrado Evento) : ICommand<bool>;

/// <summary>Las citas de un lead cerrado dejan de recordarse. No guarda: lo hace el consumidor, con el inbox.</summary>
public sealed class CerrarLeadManejador(ICitaRepositorio citas) : ICommandHandler<CerrarLeadComando, bool>
{
    public async Task<Result<bool>> HandleAsync(CerrarLeadComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var e = comando.Evento;
        var asesor = await citas.AsesorDeAsync(e.IdLead, cancelacion).ConfigureAwait(false);
        if (asesor is null)
        {
            // Puede adelantarse al aviso de asignación: cualquiera posterior lo pisa, el cierre se queda.
            asesor = AsesorLead.Nuevo(e.IdLead, e.IdAsesor, DateTimeOffset.MinValue);
            citas.Agregar(asesor);
        }

        asesor.Cerrar(e.OcurridoEn);
        foreach (var cita in await citas.DeLeadAsync(e.IdLead, cancelacion).ConfigureAwait(false))
        {
            cita.DejarDeRecordar();
        }

        return true;
    }
}

public sealed class LeadCerradoConsumidor<TContexto>(
    IServiceScopeFactory alcances,
    ConexionRabbitMq conexion,
    IOptions<OpcionesRabbitMq> opciones,
    ILogger<LeadCerradoConsumidor<TContexto>> registro
) : IdempotentConsumer<LeadCerrado, TContexto>(alcances, conexion, opciones, registro)
    where TContexto : JulyDbContext
{
    protected override string ClaveEnrutamiento => LeadCerrado.Clave;

    protected override async Task ProcesarAsync(
        LeadCerrado evento,
        TContexto contexto,
        IServiceProvider servicios,
        CancellationToken cancelacion
    ) =>
        await servicios
            .GetRequiredService<ICommandHandler<CerrarLeadComando, bool>>()
            .HandleAsync(new(evento), cancelacion)
            .ConfigureAwait(false);
}
