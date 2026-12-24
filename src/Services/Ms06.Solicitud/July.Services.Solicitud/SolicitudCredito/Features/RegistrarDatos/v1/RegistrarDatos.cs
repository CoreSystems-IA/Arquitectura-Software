using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;

namespace July.Services.Solicitudes.Features.RegistrarDatos.V1;

public sealed record DatoPeticion(string? Campo, string? Valor);

public sealed record RegistrarDatosPeticion(IReadOnlyList<DatoPeticion?>? Datos);

public sealed record RegistrarDatosComando(Guid IdSolicitud, IReadOnlyList<DatoPeticion?> Datos)
    : ICommand<RegistroDto>;

public sealed class RegistrarDatosValidador : AbstractValidator<RegistrarDatosPeticion>
{
    private const int LargoValor = 1000;

    /// <summary>Los que guarda MS-06; la identidad se registra en MS-04.</summary>
    private static readonly Dictionary<string, CampoSolicitud> Propios = new[]
    {
        CampoSolicitud.Monto,
        CampoSolicitud.Plazo,
        CampoSolicitud.Destino,
        CampoSolicitud.IngresosMensuales,
        CampoSolicitud.ActividadEconomica,
    }.ToDictionary(c => ValorCls.De(c));

    public RegistrarDatosValidador()
    {
        RuleFor(p => p.Datos)
            .Must(d =>
                d is { Count: > 0 }
                && d.All(x => x?.Campo is not null && Propios.ContainsKey(x.Campo) && x.Valor?.Length <= LargoValor)
                && d.Select(x => x!.Campo).Distinct().Count() == d.Count
            )
            .WithMessage($"Envíe sin repetir: {string.Join(", ", Propios.Keys)}, cada uno con su valor.");
    }

    public static CampoSolicitud Campo(string campo) => Propios[campo];
}

/// <summary>CU-08 flujo 2, pasos 8, 9, 16, 17, 17b, 26, 27, 32d y 33d.</summary>
public sealed class RegistrarDatosManejador(
    ISolicitudRepositorio solicitudes,
    IProspectos prospectos,
    ICatalogoLineas lineas
) : ICommandHandler<RegistrarDatosComando, RegistroDto>
{
    public async Task<Result<RegistroDto>> HandleAsync(RegistrarDatosComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);

        // En el orden de CampoSolicitud: el monto antes que el plazo.
        var datos = comando
            .Datos.Select(d => (Campo: RegistrarDatosValidador.Campo(d!.Campo!), Valor: d.Valor!))
            .OrderBy(d => d.Campo)
            .ToList();
        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(comando.IdSolicitud, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.NoEncontrada;
            }

            if (solicitud.Estado != EstadoSolicitud.EnCaptura)
            {
                return Errores.Confirmada;
            }

            var vigente = true;
            async Task<string?> ValidarAsync(decimal? monto, int? plazo)
            {
                // El plazo no depende del monto: se prueba con el mínimo de la línea.
                monto ??= (
                    await lineas.ObtenerAsync(solicitud.LineaCodigo, cancelacion).ConfigureAwait(false)
                )?.MontoMinimo;
                var condiciones = monto is { } m
                    ? await lineas.CondicionesAsync(solicitud.LineaCodigo, m, plazo, cancelacion).ConfigureAwait(false)
                    : null;
                vigente &= condiciones is not null;
                return condiciones is null ? Errores.LineaNoVigente.Mensaje : condiciones.Motivo;
            }

            var errores = new List<ErrorCampo>();
            foreach (var (campo, valor) in datos)
            {
                if (await solicitud.RegistrarDatoAsync(campo, valor, ValidarAsync).ConfigureAwait(false) is { } m)
                {
                    errores.Add(new(campo, m));
                }
            }

            if (!vigente)
            {
                return Errores.LineaNoVigente;
            }

            // Antes de guardar: si MS-04 no responde, no queda nada a medias.
            var (pendiente, _) = await prospectos.PendienteAsync(solicitud, cancelacion).ConfigureAwait(false);
            if (await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return new RegistroDto(errores, pendiente);
            }
        }

        return Errores.Cambio;
    }
}
