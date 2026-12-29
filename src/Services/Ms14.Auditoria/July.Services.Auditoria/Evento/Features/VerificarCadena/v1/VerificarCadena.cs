using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Results;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Dtos.V1;

namespace July.Services.Auditoria.Features.VerificarCadena.V1;

public sealed record VerificarCadenaConsulta : IQuery<VerificacionDto>;

/// <summary>Recalcula la cadena por tramos y se detiene en la primera fila con problema (C2).</summary>
public sealed class VerificarCadenaManejador(IBitacoraRepositorio bitacora)
    : IQueryHandler<VerificarCadenaConsulta, VerificacionDto>
{
    public const int Tramo = 500;

    public async Task<Result<VerificacionDto>> HandleAsync(
        VerificarCadenaConsulta consulta,
        CancellationToken cancelacion
    )
    {
        long secuencia = 0;
        long verificados = 0;
        byte[]? hash = null;
        while (true)
        {
            var tramo = await bitacora
                .ListarAsync(new(null, null, null, null, secuencia), Tramo, cancelacion)
                .ConfigureAwait(false);
            foreach (var evento in tramo)
            {
                if (evento.Revisar(secuencia, hash) is { } problema)
                {
                    return new VerificacionDto(false, verificados, evento.Secuencia, problema);
                }

                (secuencia, hash) = (evento.Secuencia, evento.Hash);
                verificados++;
            }

            if (tramo.Count < Tramo)
            {
                return new VerificacionDto(true, verificados, null, null);
            }
        }
    }
}
