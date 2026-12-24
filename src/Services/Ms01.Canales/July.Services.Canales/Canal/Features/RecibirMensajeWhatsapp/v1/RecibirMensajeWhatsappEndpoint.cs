using System.Buffers;
using July.BuildingBlocks.Core.Cqrs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;

public static class RecibirMensajeWhatsappEndpoint
{
    public static RouteHandlerBuilder MapRecibirMensajeWhatsapp(this IEndpointRouteBuilder rutas) =>
        rutas.MapPost(
            "/v1/canales/whatsapp/webhook",
            async (
                HttpRequest peticion,
                [FromHeader(Name = "X-Hub-Signature-256")] string? firma,
                ICommandHandler<RecibirMensajeWhatsappComando, int> manejador,
                CancellationToken cancelacion
            ) =>
            {
                // Se lee como mucho un byte de más: el manejador rechaza lo que pasa del límite.
                var tope = RecibirMensajeWhatsappManejador.LargoMaximoCuerpo + 1;
                var lectura = await peticion.BodyReader.ReadAtLeastAsync(tope, cancelacion).ConfigureAwait(false);
                var cuerpo = lectura.Buffer.Slice(0, Math.Min(tope, lectura.Buffer.Length)).ToArray();
                peticion.BodyReader.AdvanceTo(lectura.Buffer.End);
                var resultado = await manejador.HandleAsync(new(cuerpo, firma), cancelacion).ConfigureAwait(false);
                return resultado.Exito ? Results.Ok() : ResultadosHttp.Problema(resultado.Error);
            }
        );
}
