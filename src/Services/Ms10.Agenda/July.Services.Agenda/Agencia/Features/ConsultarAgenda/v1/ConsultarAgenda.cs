using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;

namespace July.Services.Agenda.Features.ConsultarAgenda.V1;

public sealed record ListarAgenciasConsulta : IQuery<IReadOnlyList<AgenciaDto>>;

public sealed record ConsultarAgendaConsulta(string Agencia, DateTimeOffset Desde, DateTimeOffset? Hasta)
    : IQuery<HorariosDto>;

public sealed class ListarAgenciasManejador(IAgenciaRepositorio agencias)
    : IQueryHandler<ListarAgenciasConsulta, IReadOnlyList<AgenciaDto>>
{
    public async Task<Result<IReadOnlyList<AgenciaDto>>> HandleAsync(
        ListarAgenciasConsulta consulta,
        CancellationToken cancelacion
    )
    {
        var activas = await agencias.ActivasAsync(cancelacion).ConfigureAwait(false);
        return Result.Ok<IReadOnlyList<AgenciaDto>>([.. activas.Select(AgenciaDto.De)]);
    }
}

/// <summary><c>Colaborador.consultarAgenda</c>: CU-08 flujo 2, pasos 78 a 80 y A14.</summary>
public sealed class ConsultarAgendaManejador(IAgenciaRepositorio agencias, TimeProvider reloj)
    : IQueryHandler<ConsultarAgendaConsulta, HorariosDto>
{
    public const int Maximo = 20;

    public async Task<Result<HorariosDto>> HandleAsync(ConsultarAgendaConsulta consulta, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var agencia = await agencias.ObtenerAsync(consulta.Agencia, cancelacion).ConfigureAwait(false);
        if (agencia is not { Activa: true })
        {
            return Errores.AgenciaNoEncontrada;
        }

        // Solo futuros: un instante después de ahora como mínimo.
        var minimo = reloj.GetUtcNow().AddTicks(10);
        var desde = consulta.Desde > minimo ? consulta.Desde : minimo;
        var libres = await agencias
            .LibresAsync(agencia.Codigo, desde, consulta.Hasta, Maximo, cancelacion)
            .ConfigureAwait(false);
        return new HorariosDto(agencia.Codigo, libres);
    }
}
