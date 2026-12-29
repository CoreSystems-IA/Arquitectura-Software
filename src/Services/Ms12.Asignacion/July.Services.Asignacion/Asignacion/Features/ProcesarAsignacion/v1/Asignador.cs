using July.BuildingBlocks.Core.Messaging;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Models;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Notificaciones;

namespace July.Services.Asignacion.Features.ProcesarAsignacion.V1;

/// <summary>Elige y asigna, igual para el trabajo y para el jefe. No guarda.</summary>
public sealed class Asignador(
    IColaboradorRepositorio colaboradores,
    IAsignacionRepositorio asignaciones,
    IEventPublisher publicador
)
{
    /// <summary><c>false</c> si nadie tiene cupo; no cambia nada.</summary>
    public async Task<bool> AsignarAsync(
        Models.Asignacion asignacion,
        ReglaNegocio regla,
        DateTimeOffset ahora,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(asignacion);
        // Primero los asesores (con su versión) y después su carga: si otro les da un lead, el guardado choca.
        var asesores = await colaboradores.DisponiblesAsync(asignacion.Linea!, cancelacion).ConfigureAwait(false);
        var cargas = await asignaciones
            .CargasAsync([.. asesores.Select(a => a.IdColaborador)], cancelacion)
            .ConfigureAwait(false);
        var reasignado = asignacion.IdAsesor is not null || asignacion.IdAsesorAnterior is not null;
        var elegido = asignacion.Elegir(
            regla,
            asesores.Select(a => new Candidato(a.IdColaborador, a.Agencia, cargas.GetValueOrDefault(a.IdColaborador)))
        );
        if (elegido is not { } idAsesor)
        {
            return false;
        }

        asesores.Single(a => a.IdColaborador == idAsesor).OcuparCupo();
        asignacion.Asignar(regla, idAsesor, ahora);
        var vence = asignacion.VenceEn!.Value;
        await publicador
            .PublishAsync(
                new AsesorAsignado(asignacion.IdLead, idAsesor, regla.IdRegla, ahora, vence) { OcurridoEn = ahora },
                cancelacion
            )
            .ConfigureAwait(false);
        await publicador
            .PublishAsync(
                new EnviarAviso
                {
                    IdColaboradorDestino = idAsesor,
                    Contenido =
                        $"Se te asignó el lead {asignacion.IdLead}. Acéptalo antes del {vence:yyyy-MM-dd HH:mm} UTC.",
                },
                cancelacion
            )
            .ConfigureAwait(false);
        if (reasignado)
        {
            await AvisarJefeAsync($"El lead {asignacion.IdLead} se reasignó.", cancelacion).ConfigureAwait(false);
        }

        return true;
    }

    public Task AvisarJefeAsync(string contenido, CancellationToken cancelacion) =>
        publicador.PublishAsync(
            new EnviarAviso { RolDestino = RolColaborador.JefeComercial, Contenido = contenido },
            cancelacion
        );
}
