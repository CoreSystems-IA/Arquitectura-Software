using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Features.ConsultarRevision.V1;

/// <summary>Quién lee: el Comité ve las que llegaron a resolución; el asesor, las de sus leads.</summary>
public sealed record LectorSolicitud(bool Comite, Guid? Asesor);

public sealed record ObtenerRevisionConsulta(Guid IdSolicitud, LectorSolicitud Lector) : IQuery<SolicitudRevisionDto>;

public sealed record ListarRevisionesConsulta(EstadoSolicitud? Estado, Guid? IdLead, LectorSolicitud Lector)
    : IQuery<IReadOnlyList<SolicitudRevisionDto>>;

/// <summary>Sin cédula, teléfono, correo, nombres ni texto libre del prospecto.</summary>
public sealed record SolicitudRevisionDto(
    Guid IdSolicitud,
    Guid IdLead,
    string Linea,
    decimal? Monto,
    int? Plazo,
    EstadoSolicitud Estado,
    ResultadoPrecalificacion? Resultado,
    decimal? CapacidadPago,
    bool ResultadoCondicionado,
    IReadOnlyList<string> Factores,
    string? NumeroCasoRevision,
    IReadOnlyList<string> Documentos
)
{
    public static SolicitudRevisionDto De(SolicitudCredito s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(
            s.IdSolicitud,
            s.IdLead,
            s.LineaCodigo,
            s.Monto,
            s.Plazo,
            s.Estado,
            s.Resultado,
            s.CapacidadPago,
            s.ResultadoCondicionado,
            s.Factores,
            s.NumeroCasoRevision,
            s.Documentos
        );
    }
}

public sealed class ObtenerRevisionManejador(ISolicitudRepositorio solicitudes)
    : IQueryHandler<ObtenerRevisionConsulta, SolicitudRevisionDto>
{
    public async Task<Result<SolicitudRevisionDto>> HandleAsync(
        ObtenerRevisionConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var s = await solicitudes.ObtenerAsync(consulta.IdSolicitud, cancelacion).ConfigureAwait(false);
        // La que no le toca es «no existe»: no confirma que el identificador sea válido.
        if (s is null || !await Visibilidad.VeAsync(solicitudes, s, consulta.Lector, cancelacion).ConfigureAwait(false))
        {
            return Errores.NoEncontrada;
        }

        return SolicitudRevisionDto.De(s);
    }
}

public sealed class ListarRevisionesManejador(ISolicitudRepositorio solicitudes)
    : IQueryHandler<ListarRevisionesConsulta, IReadOnlyList<SolicitudRevisionDto>>
{
    public const int Maximo = 100;

    public async Task<Result<IReadOnlyList<SolicitudRevisionDto>>> HandleAsync(
        ListarRevisionesConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var (estado, idLead, lector) = consulta;
        List<SolicitudCredito> filas = [];
        if (idLead is { } lead)
        {
            var s = await solicitudes.BuscarPorLeadAsync(lead, cancelacion).ConfigureAwait(false);
            if (
                s is not null
                && (estado is null || s.Estado == estado)
                && await Visibilidad.VeAsync(solicitudes, s, lector, cancelacion).ConfigureAwait(false)
            )
            {
                filas.Add(s);
            }
        }
        else
        {
            if (lector.Comite)
            {
                // Sin filtro, lo que espera resolución.
                var pedidos = estado ?? EstadoSolicitud.EnResolucion;
                if (Visibilidad.DelComite.Contains(pedidos))
                {
                    filas.AddRange(
                        await solicitudes.PorEstadoAsync([pedidos], Maximo, cancelacion).ConfigureAwait(false)
                    );
                }
            }

            if (lector.Asesor is { } asesor)
            {
                filas.AddRange(
                    await solicitudes.DeAsesorAsync(asesor, estado, Maximo, cancelacion).ConfigureAwait(false)
                );
            }
        }

        return Result.Ok<IReadOnlyList<SolicitudRevisionDto>>([
            .. filas
                .DistinctBy(s => s.IdSolicitud)
                .OrderByDescending(s => s.CreadaEn)
                .Take(Maximo)
                .Select(SolicitudRevisionDto.De),
        ]);
    }
}

internal static class Visibilidad
{
    public static readonly EstadoSolicitud[] DelComite =
    [
        EstadoSolicitud.EnResolucion,
        EstadoSolicitud.Aprobada,
        EstadoSolicitud.Negada,
    ];

    public static async Task<bool> VeAsync(
        ISolicitudRepositorio solicitudes,
        SolicitudCredito s,
        LectorSolicitud lector,
        CancellationToken cancelacion
    ) =>
        (lector.Comite && DelComite.Contains(s.Estado))
        || (
            lector.Asesor is { } asesor
            && (await solicitudes.AsesorDeAsync(s.IdLead, cancelacion).ConfigureAwait(false))?.IdAsesor == asesor
        );
}
