using System.Globalization;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Conversaciones.Features.EnviarPlantillaCita.V1;

/// <summary>RECORDATORIO o REACTIVACION. Devuelve <c>false</c> si no se le debe escribir.</summary>
public sealed record EnviarPlantillaCitaComando(
    TipoPlantilla Tipo,
    Guid IdLead,
    string Agencia,
    DateTimeOffset FechaHora,
    Guid IdCita
) : ICommand<bool>;

/// <summary>
/// CU-08 flujo 3, pasos 28 a 31 y 35e a 38e. Sale aunque la conversación esté DERIVADA y no cambia su estado. No
/// guarda: lo hace el consumidor.
/// </summary>
public sealed class EnviarPlantillaCitaManejador(
    IConversacionRepositorio conversaciones,
    IPlantillaRepositorio plantillas,
    IParametroRepositorio parametros,
    IProspectos prospectos,
    ILeads leads,
    IAgenda agenda,
    ICatalogoLineas catalogo,
    Salida salida,
    IEventPublisher publicador,
    TimeProvider reloj
) : ICommandHandler<EnviarPlantillaCitaComando, bool>
{
    private static readonly TimeZoneInfo Ecuador = TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil");

    public async Task<Result<bool>> HandleAsync(EnviarPlantillaCitaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var lead = await leads.ObtenerAsync(comando.IdLead, cancelacion).ConfigureAwait(false);
        var c = await conversaciones.ObtenerAsync(lead.IdConversacion, cancelacion).ConfigureAwait(false);
        if (c is null)
        {
            return Errores.NoEncontrada;
        }

        // Una cita que ya pasó no se recuerda.
        if (
            c.Estado == EstadoConversacion.Cerrada
            // El cierre puede no haber llegado todavía aquí.
            || lead.Estado is EstadoLead.Desembolsado or EstadoLead.Perdido
            || c.UltimoPaso == Pasos.Retirado
            || comando.FechaHora <= reloj.GetUtcNow()
        )
        {
            return false;
        }

        var prospecto = await prospectos.ObtenerAsync(c.IdProspecto, cancelacion).ConfigureAwait(false);
        if (prospecto.ConsentimientoAceptado != true)
        {
            return false;
        }

        var plantilla = await plantillas.VigenteAsync(comando.Tipo, cancelacion).ConfigureAwait(false);
        if (plantilla is null)
        {
            await AvisarAdministradorAsync(comando, "no hay plantilla publicada", cancelacion).ConfigureAwait(false);
            return false;
        }

        var variables = PlantillaMensaje.VariablesDe(plantilla.Texto);
        var datos = (await parametros.VigentesAsync(cancelacion).ConfigureAwait(false)).ToDictionary(
            p => p.Clave,
            p => p.Valor
        );
        datos["nombre"] = prospecto.Nombres?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
            ?? "de nuevo";
        var local = TimeZoneInfo.ConvertTime(comando.FechaHora, Ecuador);
        datos["fechaCita"] = local.ToString("dd/MM/yyyy 'a las' HH:mm", CultureInfo.InvariantCulture);
        if (variables.Contains("agencia"))
        {
            var agencias = await agenda.AgenciasAsync(cancelacion).ConfigureAwait(false);
            datos["agencia"] = agencias.FirstOrDefault(a => a.Codigo == comando.Agencia)?.Nombre ?? comando.Agencia;
        }

        if (variables.Contains("documentos"))
        {
            var requisitos = await catalogo
                .RequisitosAsync(lead.Linea, prospecto.CondicionSocio ?? CondicionSocio.PorVerificar, cancelacion)
                .ConfigureAwait(false);
            datos["documentos"] = requisitos is { Count: > 0 }
                ? string.Join("; ", requisitos)
                : "los documentos que te indique tu asesor";
        }

        if (variables.Any(v => !datos.ContainsKey(v)))
        {
            await AvisarAdministradorAsync(comando, "pide un valor que no está vigente", cancelacion)
                .ConfigureAwait(false);
            return false;
        }

        var destino = await salida.DestinoAsync(c, cancelacion).ConfigureAwait(false);
        await salida
            .DecirAsync(
                c,
                destino,
                plantilla.Componer(datos),
                [.. plantilla.Opciones.OrderBy(o => o.Orden).Select(o => o.Texto)],
                cancelacion,
                tipo: TipoMensaje.Plantilla
            )
            .ConfigureAwait(false);
        c.EsperarConfirmacion(comando.IdCita);
        return true;
    }

    private Task AvisarAdministradorAsync(
        EnviarPlantillaCitaComando comando,
        string motivo,
        CancellationToken cancelacion
    ) =>
        publicador.PublishAsync(
            new EnviarAviso
            {
                RolDestino = RolColaborador.Administrador,
                Contenido =
                    $"No se envió la plantilla {ValorCls.De(comando.Tipo)} del lead {comando.IdLead}: {motivo}.",
            },
            cancelacion
        );
}
