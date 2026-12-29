using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Models;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace July.Services.Entrega.Features.SincronizarCrm.V1;

/// <summary>Devuelve <c>true</c> si el CRM aceptó el lead y quedó anotado.</summary>
public sealed record SincronizarCrmComando(Guid IdLead) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 3, pasos 7 a 12, 8b y 10c a 12c. Primero reclama la fila, así dos réplicas no envían dos veces. Si el
/// proceso cae tras crear en el CRM, al vencer la reclamación <c>buscarLead</c> lo encuentra.
/// </summary>
public sealed partial class SincronizarCrmManejador(
    ISincronizacionRepositorio entregas,
    IFichaRepositorio fichas,
    IProspectos prospectos,
    ICrmCooperativa crm,
    IEventPublisher publicador,
    TimeProvider reloj,
    IOptions<OpcionesCrm> opciones,
    ILogger<SincronizarCrmManejador> registro
) : ICommandHandler<SincronizarCrmComando, bool>
{
    public static readonly TimeSpan Vuelo = TimeSpan.FromMinutes(2);

    private const int Choques = 3;

    public async Task<Result<bool>> HandleAsync(SincronizarCrmComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var entrega = await entregas.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
        var ahora = reloj.GetUtcNow();
        if (entrega is null || !entrega.Toca(ahora))
        {
            return false;
        }

        entrega.Reclamar(ahora + Vuelo);
        if (!await entregas.GuardarAsync(cancelacion).ConfigureAwait(false))
        {
            return false;
        }

        var version = entrega.Version;
        var ficha = await fichas.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
        if (ficha?.GeneradaEn is null)
        {
            entrega.Cancelar(reloj.GetUtcNow());
            await entregas.GuardarAsync(cancelacion).ConfigureAwait(false);
            return false;
        }

        string idCrm;
        LeadCrm enviado;
        try
        {
            var conocido = entrega.IdCrm ?? entrega.IdCrmCompartido;
            if (conocido is null)
            {
                if (!await ConsienteAsync(ficha, entrega, cancelacion).ConfigureAwait(false))
                {
                    return false;
                }

                conocido = await crm.BuscarLeadAsync(ficha.Cedula, ficha.Telefono, cancelacion).ConfigureAwait(false);
            }

            if (!await ConsienteAsync(ficha, entrega, cancelacion).ConfigureAwait(false))
            {
                return false;
            }

            enviado = LeadCrm.De(ficha);
            idCrm = await crm.SincronizarLeadAsync(enviado, conocido, cancelacion).ConfigureAwait(false);
        }
        catch (DependenciaNoDisponibleException ex)
        {
            SinRespuesta(registro, comando.IdLead, ex.Error.Codigo);
            var momento = reloj.GetUtcNow();
            entrega.Posponer(momento + opciones.Value.EsperaInicial, momento);
            await entregas.GuardarAsync(cancelacion).ConfigureAwait(false);
            return false;
        }
        catch (CrmNoDisponibleException)
        {
            SinRespuesta(registro, comando.IdLead, "MS11.CRM_NO_DISPONIBLE");
            await FallarAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
            return false;
        }

        return await AnotarAsync(comando.IdLead, idCrm, version, enviado.EsCierre, cancelacion).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "El lead {IdLead} no llegó al CRM ({Codigo}).")]
    private static partial void SinRespuesta(ILogger registro, Guid idLead, string codigo);

    /// <summary>Antes de cada llamada al CRM. Sin respuesta de MS-04 no se envía.</summary>
    private async Task<bool> ConsienteAsync(
        FichaLead ficha,
        Models.SincronizacionCrm entrega,
        CancellationToken cancelacion
    )
    {
        var prospecto = await prospectos.ObtenerAsync(ficha.IdProspecto, cancelacion).ConfigureAwait(false)
            ?? throw new DependenciaNoDisponibleException(
                Error.NoDisponible("MS11.PROSPECTO_NO_ENCONTRADO", "El prospecto no está.")
            );
        if (prospecto.ConsentimientoAceptado)
        {
            return true;
        }

        ficha.Descartar();
        entrega.Cancelar(reloj.GetUtcNow());
        await entregas.GuardarAsync(cancelacion).ConfigureAwait(false);
        return false;
    }

    private async Task<bool> AnotarAsync(
        Guid idLead,
        string idCrm,
        int version,
        bool cierre,
        CancellationToken cancelacion
    )
    {
        for (var intento = 0; intento < Choques; intento++)
        {
            var (entrega, ficha) = await RecargarAsync(idLead, cancelacion).ConfigureAwait(false);
            var otro = await entregas.EsDeOtroAsync(idCrm, idLead, cancelacion).ConfigureAwait(false);
            var ahora = reloj.GetUtcNow();
            if (entrega.Enviada(idCrm, otro, version, ahora))
            {
                await publicador
                    .PublishAsync(
                        new LeadSincronizado(
                            idLead,
                            ficha.IdProspecto,
                            ficha.IdConversacion,
                            ficha.Linea!,
                            ficha.EstadoLead!.Value
                        )
                        {
                            IdCrm = entrega.IdCrm,
                            OcurridoEn = ahora,
                        },
                        cancelacion
                    )
                    .ConfigureAwait(false);
                if (cierre && ficha.IdAsesor is { } asesor && entrega.AvisarCierre(ahora))
                {
                    await publicador
                        .PublishAsync(
                            new EnviarAviso
                            {
                                OcurridoEn = ahora,
                                IdColaboradorDestino = asesor,
                                Contenido = $"El lead {idLead} quedó cerrado y el CRM está actualizado.",
                            },
                            cancelacion
                        )
                        .ConfigureAwait(false);
                }
            }

            if (await entregas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return true;
            }
        }

        // La reclamación vence y se reenvía: el CRM actualiza el mismo registro.
        return false;
    }

    private async Task FallarAsync(Guid idLead, CancellationToken cancelacion)
    {
        for (var intento = 0; intento < Choques; intento++)
        {
            var (entrega, ficha) = await RecargarAsync(idLead, cancelacion).ConfigureAwait(false);
            var ahora = reloj.GetUtcNow();
            if (entrega.Fallar(opciones.Value.MaxIntentos, opciones.Value.EsperaInicial, ahora))
            {
                await publicador
                    .PublishAsync(
                        new SincronizacionFallida(
                            idLead,
                            ficha.IdProspecto,
                            ficha.IdConversacion,
                            ficha.Linea!,
                            ficha.EstadoLead!.Value
                        )
                        {
                            OcurridoEn = ahora,
                        },
                        cancelacion
                    )
                    .ConfigureAwait(false);
                await publicador
                    .PublishAsync(
                        new EnviarAviso
                        {
                            RolDestino = RolColaborador.JefeComercial,
                            Contenido = $"El lead {idLead} sigue pendiente en el CRM: se agotaron los reintentos.",
                        },
                        cancelacion
                    )
                    .ConfigureAwait(false);
            }

            if (await entregas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    private async Task<(Models.SincronizacionCrm Entrega, FichaLead Ficha)> RecargarAsync(
        Guid idLead,
        CancellationToken cancelacion
    )
    {
        entregas.Olvidar();
        var entrega = await entregas.ObtenerAsync(idLead, cancelacion).ConfigureAwait(false);
        var ficha = await fichas.ObtenerAsync(idLead, cancelacion).ConfigureAwait(false);
        return (entrega!, ficha!);
    }
}
