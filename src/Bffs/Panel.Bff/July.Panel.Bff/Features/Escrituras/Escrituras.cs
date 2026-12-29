using System.Globalization;
using System.Net.Http.Headers;
using July.Panel.Bff.Clients;
using July.Panel.Bff.Models;
using July.Services.Shared.Seguridad;
using MS = July.Services.Shared.Recursos.NombresRecursos.Servicios;

namespace July.Panel.Bff.Features.Escrituras;

/// <summary>Una acción de colaborador: en el BFF es <c>/v1/panel/…</c> y en el servicio <c>/v1/…</c>.</summary>
public sealed record Escritura(string Metodo, string Ruta, string Servicio, params string[] Roles);

public static class Escrituras
{
    /// <summary>Lista cerrada: nada fuera de ella sale del BFF.</summary>
    public static readonly IReadOnlyList<Escritura> Permitidas =
    [
        new("POST", "/plantillas", MS.Ms02Conversacion, RolesPanel.Administrador),
        new("POST", "/parametros", MS.Ms02Conversacion, RolesPanel.Administrador),
        new("POST", "/parametros/{id:guid}/aprobacion", MS.Ms02Conversacion, RolesPanel.ProductosCredito),
        new("POST", "/parametros/{id:guid}/rechazo", MS.Ms02Conversacion, RolesPanel.ProductosCredito),
        new("POST", "/conversaciones/{id:guid}/aceptacion", MS.Ms02Conversacion, RolesPanel.Asesor),
        new("POST", "/conversaciones/{id:guid}/mensajes", MS.Ms02Conversacion, RolesPanel.Asesor),
        new("POST", "/leads/{id:guid}/cierre", MS.Ms05Leads, RolesPanel.Asesor),
        new("POST", "/solicitudes/{id:guid}/documentos", MS.Ms06Solicitud, RolesPanel.Asesor),
        new("POST", "/solicitudes/{id:guid}/resolucion/envio", MS.Ms06Solicitud, RolesPanel.Asesor),
        new("POST", "/solicitudes/{id:guid}/resolucion", MS.Ms06Solicitud, RolesPanel.ComiteCredito),
        new("POST", "/lineas-credito", MS.Ms08Catalogo, RolesPanel.ProductosCredito),
        new("POST", "/reglas-precalificacion", MS.Ms09Precalificacion, RolesPanel.ComiteCredito),
        new("PUT", "/agencias/{codigo}", MS.Ms10Agenda, RolesPanel.Administrador),
        new("POST", "/agencias/{codigo}/horarios", MS.Ms10Agenda, RolesPanel.Agencia),
        new("POST", "/citas/{id:guid}/atencion", MS.Ms10Agenda, RolesPanel.Agencia),
        new("PUT", "/citas/{id:guid}/recordatorio", MS.Ms10Agenda, RolesPanel.Asesor),
        new("POST", "/reglas-prioridad", MS.Ms11Entrega, RolesPanel.JefeComercial),
        new("POST", "/entregas/{idLead:guid}/reintento", MS.Ms11Entrega, RolesPanel.JefeComercial),
        new("PUT", "/colaboradores/{id:guid}", MS.Ms12Asignacion, RolesPanel.Administrador),
        new("PUT", "/asesores/yo/disponibilidad", MS.Ms12Asignacion, RolesPanel.Asesor),
        new("POST", "/reglas-enrutamiento", MS.Ms12Asignacion, RolesPanel.JefeComercial),
        new("POST", "/asignaciones/{idLead:guid}/aceptacion", MS.Ms12Asignacion, RolesPanel.Asesor),
        new("POST", "/asignaciones/{idLead:guid}/reasignacion", MS.Ms12Asignacion, RolesPanel.JefeComercial),
        new("POST", "/avisos/{id:guid}/lectura", MS.Ms13Notificaciones, [.. RolesPanel.Todos]),
    ];

    public static IEndpointRouteBuilder MapEscrituras(this IEndpointRouteBuilder rutas)
    {
        foreach (var escritura in Permitidas)
        {
            rutas
                .MapMethods(
                    Lecturas.Lecturas.Base + escritura.Ruta,
                    [escritura.Metodo],
                    (HttpContext http, Servicios s) => ReenviarAsync(escritura, http, s)
                )
                .RequireAuthorization(p => p.RequireRole(escritura.Roles));
        }

        return rutas;
    }

    private static async Task<IResult> ReenviarAsync(Escritura escritura, HttpContext http, Servicios servicios)
    {
        // La ruta del servicio es la misma sin «/panel»; los valores, codificados.
        var destino = "/v1" + escritura.Ruta;
        foreach (var (nombre, valor) in http.Request.RouteValues)
        {
            var texto = Convert.ToString(valor, CultureInfo.InvariantCulture);
            if (!Rutas.Segmento(texto))
            {
                return Results.NotFound();
            }

            destino = destino
                .Replace($"{{{nombre}:guid}}", Uri.EscapeDataString(texto!), StringComparison.Ordinal)
                .Replace($"{{{nombre}}}", Uri.EscapeDataString(texto!), StringComparison.Ordinal);
        }

        using var cuerpo = new MemoryStream();
        await http.Request.Body.CopyToAsync(cuerpo, http.RequestAborted).ConfigureAwait(false);
        using var peticion = new HttpRequestMessage(new HttpMethod(escritura.Metodo), destino);
        if (cuerpo.Length > 0)
        {
            peticion.Content = new ByteArrayContent(cuerpo.ToArray());
            if (MediaTypeHeaderValue.TryParse(http.Request.ContentType, out var tipo))
            {
                peticion.Content.Headers.ContentType = tipo;
            }
        }

        var r = await servicios
            .EnviarAsync(escritura.Servicio, peticion, http.Autorizacion(), http.RequestAborted)
            .ConfigureAwait(false);

        // Cuerpo, estado y error del servicio. Lo que devuelve con éxito también sale enmascarado.
        if (r.Estado == 0)
        {
            return ResultadosHttp.Problema(Rutas.NoDisponible);
        }

        if (r.Cuerpo is null)
        {
            return Results.StatusCode(r.Estado);
        }

        return r.Ok
            ? Results.Json(Enmascarado.Aplicar(r.Cuerpo), statusCode: r.Estado)
            : Results.Json(r.Cuerpo, contentType: "application/problem+json", statusCode: r.Estado);
    }
}
