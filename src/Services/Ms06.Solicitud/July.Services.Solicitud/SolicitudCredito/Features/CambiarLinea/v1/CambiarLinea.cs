using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Features.IniciarSolicitud.V1;

namespace July.Services.Solicitudes.Features.CambiarLinea.V1;

public sealed record CambiarLineaPeticion(string? Linea);

public sealed record CambiarLineaComando(Guid IdSolicitud, string Linea) : ICommand<CambioLineaDto>;

public sealed class CambiarLineaValidador : AbstractValidator<CambiarLineaPeticion>
{
    public CambiarLineaValidador() =>
        RuleFor(p => p.Linea).Must(IniciarSolicitudValidador.EsLinea).WithMessage("No es un código de línea.");
}

/// <summary>CU-08 flujo 2, A9: el prospecto cambia de línea.</summary>
public sealed class CambiarLineaManejador(ISolicitudRepositorio solicitudes, ICatalogoLineas lineas)
    : ICommandHandler<CambiarLineaComando, CambioLineaDto>
{
    public async Task<Result<CambioLineaDto>> HandleAsync(CambiarLineaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        var codigo = comando.Linea;
        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(comando.IdSolicitud, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.NoEncontrada;
            }

            var enCaptura = solicitud.Estado == EstadoSolicitud.EnCaptura;
            var misma = solicitud.LineaCodigo == codigo;
            if (misma && enCaptura)
            {
                return new CambioLineaDto(SolicitudDto.De(solicitud), null);
            }

            if (!misma && !solicitud.Editable)
            {
                return Errores.EnResolucion;
            }

            var linea = await lineas.ObtenerAsync(codigo, cancelacion).ConfigureAwait(false);
            if (linea is null)
            {
                return Errores.LineaNoVigente;
            }

            Condiciones? monto = new(null);
            if (solicitud.Monto is { } m)
            {
                monto = await lineas.CondicionesAsync(codigo, m, null, cancelacion).ConfigureAwait(false);
            }

            Condiciones? plazo = new(null);
            if (solicitud.Plazo is { } p)
            {
                plazo = await lineas.CondicionesAsync(codigo, linea.MontoMinimo, p, cancelacion).ConfigureAwait(false);
            }

            if (monto is null || plazo is null)
            {
                return Errores.LineaNoVigente;
            }

            // Confirmada: el motivo sale también al repetir, para quien no recibió la respuesta.
            var motivo = enCaptura ? null : monto.Motivo ?? plazo.Motivo;
            if (!misma)
            {
                solicitud.CambiarLinea(codigo, monto.Motivo is null, plazo.Motivo is null);
                if (!await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
                {
                    continue;
                }
            }

            return new CambioLineaDto(SolicitudDto.De(solicitud), motivo);
        }

        return Errores.Cambio;
    }
}
