using System.Text.Json;
using System.Text.Json.Nodes;
using July.Services.Shared.Recursos;

namespace July.Panel.Bff.Clients;

/// <summary>Lo que contestó un servicio. <c>Estado</c> 0: no respondió.</summary>
public sealed record Respuesta(int Estado, JsonNode? Cuerpo)
{
    public bool Ok => Estado is >= 200 and < 300;

    /// <summary>No respondió o falló por su cuenta.</summary>
    public bool Caido => Estado is 0 or >= 500;
}

/// <summary>Llama a los servicios con el JWT del colaborador: cada uno vuelve a autorizar.</summary>
public sealed class Servicios(IHttpClientFactory clientes)
{
    public static readonly string[] Todos =
    [
        NombresRecursos.Servicios.Ms02Conversacion,
        NombresRecursos.Servicios.Ms05Leads,
        NombresRecursos.Servicios.Ms06Solicitud,
        NombresRecursos.Servicios.Ms08Catalogo,
        NombresRecursos.Servicios.Ms09Precalificacion,
        NombresRecursos.Servicios.Ms10Agenda,
        NombresRecursos.Servicios.Ms11Entrega,
        NombresRecursos.Servicios.Ms12Asignacion,
        NombresRecursos.Servicios.Ms13Notificaciones,
        NombresRecursos.Servicios.Ms14Auditoria,
    ];

    public async Task<Respuesta> LeerAsync(
        string servicio,
        string ruta,
        string? autorizacion,
        CancellationToken cancelacion
    )
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Get, ruta);
        return await EnviarAsync(servicio, peticion, autorizacion, cancelacion).ConfigureAwait(false);
    }

    public async Task<Respuesta> EnviarAsync(
        string servicio,
        HttpRequestMessage peticion,
        string? autorizacion,
        CancellationToken cancelacion
    )
    {
        ArgumentNullException.ThrowIfNull(peticion);
        peticion.Headers.TryAddWithoutValidation("Authorization", autorizacion);
        try
        {
            using var cliente = clientes.CreateClient(servicio);
            using var respuesta = await cliente.SendAsync(peticion, cancelacion).ConfigureAwait(false);
            var texto = await respuesta.Content.ReadAsStringAsync(cancelacion).ConfigureAwait(false);
            return new((int)respuesta.StatusCode, texto.Length == 0 ? null : JsonNode.Parse(texto));
        }
        catch (Exception ex) when (!cancelacion.IsCancellationRequested)
        {
            // Red, tiempo límite, cortocircuito o un cuerpo que no es JSON: para el panel es lo mismo.
            _ = ex;
            return new(0, null);
        }
    }
}
