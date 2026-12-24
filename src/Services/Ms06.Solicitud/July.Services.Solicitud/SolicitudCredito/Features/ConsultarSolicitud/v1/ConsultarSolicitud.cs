using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;

namespace July.Services.Solicitudes.Features.ConsultarSolicitud.V1;

public sealed record ObtenerSolicitudConsulta(Guid IdSolicitud) : IQuery<SolicitudDto>;

public sealed record ConsultarCampoPendienteConsulta(Guid IdSolicitud) : IQuery<CampoPendienteDto>;

public sealed record ResumirSolicitudConsulta(Guid IdSolicitud) : IQuery<ResumenDto>;

/// <summary>Solo lo guardado: no llama a otros servicios. La lee también MS-09.</summary>
public sealed class ObtenerSolicitudManejador(ISolicitudRepositorio solicitudes)
    : IQueryHandler<ObtenerSolicitudConsulta, SolicitudDto>
{
    public async Task<Result<SolicitudDto>> HandleAsync(
        ObtenerSolicitudConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var solicitud = await solicitudes.ObtenerAsync(consulta.IdSolicitud, cancelacion).ConfigureAwait(false);
        return solicitud is null ? Errores.NoEncontrada : SolicitudDto.De(solicitud);
    }
}

/// <summary>CU-08 flujo 2, pasos 4, 5, 12, 13, 22 y 23.</summary>
public sealed class ConsultarCampoPendienteManejador(ISolicitudRepositorio solicitudes, IProspectos prospectos)
    : IQueryHandler<ConsultarCampoPendienteConsulta, CampoPendienteDto>
{
    public async Task<Result<CampoPendienteDto>> HandleAsync(
        ConsultarCampoPendienteConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var solicitud = await solicitudes.ObtenerAsync(consulta.IdSolicitud, cancelacion).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Errores.NoEncontrada;
        }

        var (campo, _) = await prospectos.PendienteAsync(solicitud, cancelacion).ConfigureAwait(false);
        return new CampoPendienteDto(campo);
    }
}

/// <summary>CU-08 flujo 2, pasos 28 y 29.</summary>
public sealed class ResumirSolicitudManejador(
    ISolicitudRepositorio solicitudes,
    IProspectos prospectos,
    ICatalogoLineas lineas
) : IQueryHandler<ResumirSolicitudConsulta, ResumenDto>
{
    public async Task<Result<ResumenDto>> HandleAsync(ResumirSolicitudConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var solicitud = await solicitudes.ObtenerAsync(consulta.IdSolicitud, cancelacion).ConfigureAwait(false);
        if (solicitud is null)
        {
            return Errores.NoEncontrada;
        }

        var (campo, identidad) = await prospectos.PendienteAsync(solicitud, cancelacion).ConfigureAwait(false);
        if (campo is { } falta)
        {
            return Errores.Incompleta(falta);
        }

        var linea = await lineas.ObtenerAsync(solicitud.LineaCodigo, cancelacion).ConfigureAwait(false);
        return linea is null ? Errores.LineaNoVigente : new ResumenDto(solicitud.Resumir(linea.Nombre, identidad));
    }
}
