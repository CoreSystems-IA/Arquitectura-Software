using System.Text.RegularExpressions;
using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Features.IniciarSolicitud.V1;

/// <summary>Los identificadores los elige quien llama: reintentar no duplica.</summary>
public sealed record IniciarSolicitudComando(Guid? IdSolicitud, Guid? IdLead, Guid? IdProspecto, string? Linea)
    : ICommand<SolicitudDto>;

/// <summary>Identificadores obligatorios y código de línea con la forma de MS-08.</summary>
public sealed partial class IniciarSolicitudValidador : AbstractValidator<IniciarSolicitudComando>
{
    private const string Obligatorio = "Es obligatorio.";

    public IniciarSolicitudValidador()
    {
        RuleFor(c => c.IdSolicitud).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(c => c.IdLead).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(c => c.IdProspecto).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(c => c.Linea).Must(EsLinea).WithMessage("No es un código de línea.");
    }

    /// <summary>El código va en la ruta de MS-08: solo la forma que MS-08 publica.</summary>
    public static bool EsLinea(string? linea) => linea is not null && Forma().IsMatch(linea);

    [GeneratedRegex(@"^[A-Z0-9_]{1,20}\z")]
    private static partial Regex Forma();
}

/// <summary>CU-08 flujo 2, pasos 2 y 3. Una solicitud por lead.</summary>
public sealed class IniciarSolicitudManejador(
    ISolicitudRepositorio solicitudes,
    ICatalogoLineas lineas,
    TimeProvider reloj
) : ICommandHandler<IniciarSolicitudComando, SolicitudDto>
{
    public async Task<Result<SolicitudDto>> HandleAsync(IniciarSolicitudComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var (id, lead) = (comando.IdSolicitud!.Value, comando.IdLead!.Value);
        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            if (await solicitudes.ObtenerAsync(id, cancelacion).ConfigureAwait(false) is { } misma)
            {
                return misma.IdLead == lead
                    ? SolicitudDto.De(misma)
                    : Error.Conflicto("MS06.SOLICITUD_EXISTENTE", "Ese identificador ya está en uso.");
            }

            if (await solicitudes.BuscarPorLeadAsync(lead, cancelacion).ConfigureAwait(false) is { } delLead)
            {
                return SolicitudDto.De(delLead);
            }

            if (await lineas.ObtenerAsync(comando.Linea!, cancelacion).ConfigureAwait(false) is null)
            {
                return Errores.LineaNoVigente;
            }

            var nueva = SolicitudCredito.Iniciar(
                id,
                lead,
                comando.IdProspecto!.Value,
                comando.Linea!,
                reloj.GetUtcNow()
            );
            solicitudes.Agregar(nueva);
            if (await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return SolicitudDto.De(nueva);
            }
        }

        return Errores.Cambio;
    }
}
