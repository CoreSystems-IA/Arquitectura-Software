using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;

namespace July.Services.Agenda.Features.ConsultarCita.V1;

public sealed record ObtenerCitaConsulta(Guid IdCita) : IQuery<CitaDto>;

/// <summary><c>SoloAsesor</c> con valor: quien pregunta es un asesor y solo ve las de sus leads.</summary>
public sealed record ListarCitasConsulta(Guid IdLead, Guid? SoloAsesor = null) : IQuery<IReadOnlyList<CitaDto>>;

public sealed record ListarCitasDeAgenciaConsulta(string Agencia, DateTimeOffset Desde, DateTimeOffset Hasta)
    : IQuery<IReadOnlyList<CitaDto>>;

/// <summary>Con esto July recuerda la cita (CU-08 flujo 2, paso 86).</summary>
public sealed record ListarCitasDeAsesorConsulta(Guid IdAsesor, DateTimeOffset Desde, DateTimeOffset Hasta)
    : IQuery<IReadOnlyList<CitaDto>>;

public sealed class ListarCitasDeAsesorManejador(ICitaRepositorio citas)
    : IQueryHandler<ListarCitasDeAsesorConsulta, IReadOnlyList<CitaDto>>
{
    public async Task<Result<IReadOnlyList<CitaDto>>> HandleAsync(
        ListarCitasDeAsesorConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var suyas = await citas
            .DeAsesorAsync(
                consulta.IdAsesor,
                consulta.Desde,
                consulta.Hasta,
                ListarCitasDeAgenciaManejador.Maximo,
                cancelacion
            )
            .ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<CitaDto>>([.. suyas.Select(CitaDto.De)]);
    }
}

public sealed class ListarCitasManejador(ICitaRepositorio citas)
    : IQueryHandler<ListarCitasConsulta, IReadOnlyList<CitaDto>>
{
    public async Task<Result<IReadOnlyList<CitaDto>>> HandleAsync(
        ListarCitasConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        if (
            consulta.SoloAsesor is { } asesor
            && (await citas.AsesorDeAsync(consulta.IdLead, cancelacion).ConfigureAwait(false))?.IdAsesor != asesor
        )
        {
            return Errores.SinAcceso;
        }

        var todas = await citas.DeLeadAsync(consulta.IdLead, cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<CitaDto>>([.. todas.Select(CitaDto.De)]);
    }
}

/// <summary>La agenda del Personal de agencia.</summary>
public sealed class ListarCitasDeAgenciaManejador(ICitaRepositorio citas)
    : IQueryHandler<ListarCitasDeAgenciaConsulta, IReadOnlyList<CitaDto>>
{
    public const int Maximo = 200;

    public async Task<Result<IReadOnlyList<CitaDto>>> HandleAsync(
        ListarCitasDeAgenciaConsulta consulta,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var todas = await citas
            .DeAgenciaAsync(consulta.Agencia, consulta.Desde, consulta.Hasta, Maximo, cancelacion)
            .ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<CitaDto>>([.. todas.Select(CitaDto.De)]);
    }
}

public sealed class ObtenerCitaManejador(ICitaRepositorio citas) : IQueryHandler<ObtenerCitaConsulta, CitaDto>
{
    public async Task<Result<CitaDto>> HandleAsync(ObtenerCitaConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var cita = await citas.ObtenerAsync(consulta.IdCita, cancelacion).ConfigureAwait(false);
        return cita is null ? Errores.CitaNoEncontrada : CitaDto.De(cita);
    }
}
