using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Models;

namespace July.Services.Agenda.Features.PublicarHorarios.V1;

public sealed record PublicarHorariosPeticion(IReadOnlyList<string?>? Horarios);

/// <summary><c>AgenciaDelToken</c> es el claim <c>agencia</c>: cada quien publica solo en la suya.</summary>
public sealed record PublicarHorariosComando(
    string Agencia,
    IReadOnlyList<DateTimeOffset> Horarios,
    Guid PublicadoPor,
    string? AgenciaDelToken
) : ICommand<HorariosDto>;

public sealed class PublicarHorariosValidador : AbstractValidator<PublicarHorariosPeticion>
{
    public const int Maximo = 200;

    public PublicarHorariosValidador(TimeProvider reloj) =>
        RuleFor(p => p.Horarios)
            .Cascade(CascadeMode.Stop)
            .Must(h => h is { Count: > 0 and <= Maximo })
            .WithMessage($"Entre 1 y {Maximo} horarios.")
            .Must(h => h!.All(t => FechaConZona.Leer(t, out var f) && f > reloj.GetUtcNow()))
            .WithMessage("Cada horario es una fecha y hora futura, con zona.")
            .Must(h => h!.Select(Instante).Distinct().Count() == h!.Count)
            .WithMessage("Hay horarios repetidos.");

    private static DateTimeOffset Instante(string? texto) => FechaConZona.Leer(texto, out var fecha) ? fecha : default;
}

/// <summary>El Personal de agencia publica su agenda. Publicar un horario que ya existe no hace nada.</summary>
public sealed class PublicarHorariosManejador(IAgenciaRepositorio agencias, TimeProvider reloj)
    : ICommandHandler<PublicarHorariosComando, HorariosDto>
{
    public async Task<Result<HorariosDto>> HandleAsync(PublicarHorariosComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.PublicadoPor == Guid.Empty)
        {
            return Error.Prohibido("MS10.SIN_COLABORADOR", "El token no identifica a un colaborador.");
        }

        if (!string.Equals(comando.AgenciaDelToken, comando.Agencia, StringComparison.Ordinal))
        {
            return Error.Prohibido("MS10.OTRA_AGENCIA", "Solo se publican los horarios de su agencia.");
        }

        List<DateTimeOffset> pedidos = [.. comando.Horarios.Order()];
        for (var intento = 0; intento < Guardado.Intentos; intento++)
        {
            var agencia = await agencias.ObtenerAsync(comando.Agencia, cancelacion).ConfigureAwait(false);
            if (agencia is not { Activa: true })
            {
                return Errores.AgenciaNoEncontrada;
            }

            var previos = await agencias
                .PublicadosAsync(agencia.Codigo, pedidos[0], pedidos[^1], cancelacion)
                .ConfigureAwait(false);
            foreach (var fecha in pedidos.Except(previos))
            {
                agencias.Agregar(new HorarioAgencia(agencia.Codigo, fecha, comando.PublicadoPor, reloj.GetUtcNow()));
            }

            if (await agencias.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return new HorariosDto(agencia.Codigo, pedidos);
            }
        }

        return Errores.Cambio;
    }
}
