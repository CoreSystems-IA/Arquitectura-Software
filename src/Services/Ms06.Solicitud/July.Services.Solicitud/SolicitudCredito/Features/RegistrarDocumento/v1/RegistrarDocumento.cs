using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Models;

namespace July.Services.Solicitudes.Features.RegistrarDocumento.V1;

public sealed record RegistrarDocumentoPeticion(string? Documento);

public sealed record RegistrarDocumentoComando(Guid IdSolicitud, string Documento, Guid IdAsesor)
    : ICommand<ResolucionDto>;

public sealed class RegistrarDocumentoValidador : AbstractValidator<RegistrarDocumentoPeticion>
{
    public RegistrarDocumentoValidador() =>
        RuleFor(p => p.Documento)
            .NotEmpty()
            .WithMessage("Es obligatorio.")
            .MaximumLength(SolicitudCredito.LargoDocumento)
            .WithMessage($"Admite hasta {SolicitudCredito.LargoDocumento} caracteres.");
}

/// <summary>CU-08 flujo 3, pasos 40 a 42. Solo el asesor del lead.</summary>
public sealed class RegistrarDocumentoManejador(ISolicitudRepositorio solicitudes, TimeProvider reloj)
    : ICommandHandler<RegistrarDocumentoComando, ResolucionDto>
{
    public async Task<Result<ResolucionDto>> HandleAsync(
        RegistrarDocumentoComando comando,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(comando);
        var documento = comando.Documento.Trim();
        for (var intento = 0; intento < Captura.Intentos; intento++)
        {
            var solicitud = await solicitudes.ObtenerAsync(comando.IdSolicitud, cancelacion).ConfigureAwait(false);
            if (solicitud is null)
            {
                return Errores.NoEncontrada;
            }

            var asesor = await solicitudes.AsesorDeAsync(solicitud.IdLead, cancelacion).ConfigureAwait(false);
            if (asesor?.IdAsesor != comando.IdAsesor)
            {
                return Errores.NoEsSuAsesor;
            }

            if (solicitud.Recibido(documento))
            {
                return ResolucionDto.De(solicitud);
            }

            if (solicitud.Estado != EstadoSolicitud.Confirmada)
            {
                return solicitud.Estado == EstadoSolicitud.EnCaptura ? Errores.SinConfirmar : Errores.EnResolucion;
            }

            solicitud.RegistrarDocumento(documento, comando.IdAsesor, reloj.GetUtcNow());
            if (await solicitudes.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return ResolucionDto.De(solicitud);
            }
        }

        return Errores.Cambio;
    }
}
