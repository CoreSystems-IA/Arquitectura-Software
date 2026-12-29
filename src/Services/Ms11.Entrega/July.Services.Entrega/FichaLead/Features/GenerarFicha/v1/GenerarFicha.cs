using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Models;
using July.Services.Shared.Entrega;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;
using Microsoft.Extensions.Logging;

namespace July.Services.Entrega.Features.GenerarFicha.V1;

/// <summary>Devuelve <c>true</c> si la ficha quedó armada y guardada.</summary>
public sealed record GenerarFichaComando(Guid IdLead) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 3, pasos 1 a 6 y 6a. Los eventos salen en la misma transacción que la ficha; con la revisión, entre
/// dos réplicas o contra un evento nuevo solo gana uno y el otro lo rehace.
/// </summary>
public sealed partial class GenerarFichaManejador(
    IFichaRepositorio fichas,
    IReglaRepositorio reglas,
    IProspectos prospectos,
    ILeads leads,
    ISolicitudes solicitudes,
    ISimulaciones simulaciones,
    ISincronizacionRepositorio entregas,
    IEventPublisher publicador,
    TimeProvider reloj,
    CifradorColumna cifrador,
    ILogger<GenerarFichaManejador> registro
) : ICommandHandler<GenerarFichaComando, bool>
{
    public async Task<Result<bool>> HandleAsync(GenerarFichaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var ficha = await fichas.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
        if (ficha is null || !ficha.Pendiente(reloj.GetUtcNow()))
        {
            return false;
        }

        try
        {
            return await ArmarAsync(ficha, cancelacion).ConfigureAwait(false);
        }
        catch (DependenciaNoDisponibleException ex)
        {
            SinRespuesta(registro, ficha.IdLead, ex.Error.Codigo);
            ficha.Reintentar(reloj.GetUtcNow());
            await fichas.GuardarAsync(cancelacion).ConfigureAwait(false);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "La ficha del lead {IdLead} queda pendiente ({Codigo}).")]
    private static partial void SinRespuesta(ILogger registro, Guid idLead, string codigo);

    private async Task<bool> ArmarAsync(FichaLead ficha, CancellationToken cancelacion)
    {
        var prospecto = await prospectos.ObtenerAsync(ficha.IdProspecto, cancelacion).ConfigureAwait(false);
        if (prospecto is { ConsentimientoAceptado: false })
        {
            ficha.Descartar();
            var envio = await entregas.ObtenerAsync(ficha.IdLead, cancelacion).ConfigureAwait(false);
            envio?.Cancelar(reloj.GetUtcNow());
            await fichas.GuardarAsync(cancelacion).ConfigureAwait(false);
            return false;
        }

        if (prospecto is not null && !ficha.Entregar)
        {
            ficha.SinEntrega();
            await fichas.GuardarAsync(cancelacion).ConfigureAwait(false);
            return false;
        }

        var lead = prospecto is null ? null : await leads.ObtenerAsync(ficha.IdLead, cancelacion).ConfigureAwait(false);
        if (prospecto is null || lead is null)
        {
            SinRespuesta(registro, ficha.IdLead, "MS11.LEAD_O_PROSPECTO_NO_ENCONTRADO");
            ficha.Reintentar(reloj.GetUtcNow());
            await fichas.GuardarAsync(cancelacion).ConfigureAwait(false);
            return false;
        }

        SolicitudLeida? solicitud = null;
        if (ficha.IdSolicitud is { } idSolicitud)
        {
            solicitud = await solicitudes.ObtenerAsync(idSolicitud, cancelacion).ConfigureAwait(false);
        }

        SimulacionLeida? simulacion = null;
        if ((ficha.IdSimulacion ?? solicitud?.IdSimulacionElegida) is { } idSimulacion)
        {
            simulacion = await simulaciones.ObtenerAsync(idSimulacion, cancelacion).ConfigureAwait(false);
        }

        DatosSolicitud? datosSolicitud = null;
        if (solicitud is not null)
        {
            datosSolicitud = new(
                solicitud.Monto,
                solicitud.Plazo,
                solicitud.Destino,
                solicitud.IngresosMensuales,
                solicitud.IngresosOrigen,
                solicitud.ActividadEconomica,
                solicitud.ActividadOrigen
            );
        }

        DatosSimulacion? datosSimulacion = null;
        if (simulacion is not null)
        {
            datosSimulacion = new(
                simulacion.VersionLinea,
                simulacion.Tasa,
                simulacion.CuotaMensual,
                simulacion.TotalPagar
            );
        }

        var criterios = await reglas.VigenteAsync(cancelacion).ConfigureAwait(false);

        var primera = ficha.GeneradaEn is null;
        var ahora = reloj.GetUtcNow();
        ficha.Generar(
            lead.NumeroSeguimiento,
            lead.Necesidad,
            lead.Estado,
            new(
                prospecto.Nombres,
                prospecto.Cedula,
                prospecto.Telefono,
                prospecto.Correo,
                prospecto.CondicionSocio,
                prospecto.Edad,
                prospecto.ActividadRegistrada
            ),
            datosSolicitud,
            datosSimulacion,
            ahora,
            lead.MotivoCierre
        );
        var cambioPrioridad = ficha.Priorizar(criterios);

        // Al CRM solo vuelve si cambió algo que él guarda.
        var entrega = await entregas.ObtenerAsync(ficha.IdLead, cancelacion).ConfigureAwait(false);
        if (entrega is null)
        {
            entrega = Models.SincronizacionCrm.Nueva(ficha.IdLead);
            entregas.Agregar(entrega);
        }

        entrega.Anotar(cifrador.Indice(JsonSerializer.Serialize(LeadCrm.De(ficha))), ahora);

        await publicador
            .PublishAsync(
                new FichaGenerada(ficha.IdLead, ficha.IdProspecto, ficha.IdConversacion, ficha.Linea!)
                {
                    OcurridoEn = ahora,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        if (cambioPrioridad)
        {
            await publicador
                .PublishAsync(
                    new PrioridadCalculada(ficha.IdLead, ficha.Prioridad!.Value, ficha.IdReglaPrioridad!.Value)
                    {
                        OcurridoEn = ahora,
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        // Un lead no se pierde por falta de criterios: se entrega y se avisa, una vez.
        if (criterios is null && primera)
        {
            await publicador
                .PublishAsync(
                    new EnviarAviso
                    {
                        RolDestino = RolColaborador.JefeComercial,
                        Contenido =
                            $"El lead {ficha.IdLead} se entregó sin prioridad: no hay criterios de prioridad publicados.",
                    },
                    cancelacion
                )
                .ConfigureAwait(false);
        }

        return await fichas.GuardarAsync(cancelacion).ConfigureAwait(false);
    }
}
