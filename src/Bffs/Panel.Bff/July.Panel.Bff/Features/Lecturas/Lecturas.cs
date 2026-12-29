using System.Security.Claims;
using System.Text.Json.Nodes;
using July.BuildingBlocks.Core.Results;
using July.BuildingBlocks.Security.Jwt;
using July.Panel.Bff.Clients;
using July.Panel.Bff.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using MS = July.Services.Shared.Recursos.NombresRecursos.Servicios;

namespace July.Panel.Bff.Features.Lecturas;

/// <summary>Una lectura que sale de un solo servicio.</summary>
/// <param name="Ruta">En el BFF, bajo <c>/v1/panel</c>.</param>
/// <param name="Servicio">Quién la contesta.</param>
/// <param name="Destino">Su ruta; <c>{x}</c> se toma de la del BFF.</param>
/// <param name="Roles">Los mismos que exige el servicio.</param>
/// <param name="Consulta">Parámetros que se le reenvían.</param>
public sealed record Lectura(string Ruta, string Servicio, string Destino, string[] Roles, params string[] Consulta);

/// <summary>De dónde sale cada <c>TipoPublicacion</c> (<c>consultarPublicacion</c>).</summary>
public sealed record Publicacion(string Servicio, string Destino, string[] Roles);

public static class Lecturas
{
    public const string Base = "/v1/panel";

    public static readonly IReadOnlyList<Lectura> Directas =
    [
        new("/conversaciones", MS.Ms02Conversacion, "/v1/conversaciones", Quien.Asesor),
        new("/conversaciones/{id:guid}", MS.Ms02Conversacion, "/v1/conversaciones/{id}", Quien.Asesor),
        new(
            "/citas",
            MS.Ms10Agenda,
            "/v1/citas",
            [RolesPanel.Asesor, RolesPanel.Agencia],
            "lead",
            "agencia",
            "desde",
            "hasta"
        ),
        new("/agencias", MS.Ms10Agenda, "/v1/agencias", [RolesPanel.Administrador, RolesPanel.Agencia]),
        new("/solicitudes", MS.Ms06Solicitud, "/v1/solicitudes/revision", Quien.ComiteOAsesor, "estado", "lead"),
        new("/solicitudes/{id:guid}", MS.Ms06Solicitud, "/v1/solicitudes/{id}/revision", Quien.ComiteOAsesor),
        new("/avisos", MS.Ms13Notificaciones, "/v1/avisos", [.. RolesPanel.Todos], "soloNoLeidos", "antesDe"),
        new(
            "/parametros/{clave}",
            MS.Ms02Conversacion,
            "/v1/parametros/{clave}",
            [RolesPanel.Administrador, RolesPanel.ProductosCredito]
        ),
        new("/equipo", MS.Ms12Asignacion, "/v1/colaboradores", Quien.JefeOAdmin, "rol"),
        new("/entregas", MS.Ms11Entrega, "/v1/entregas", Quien.Jefe, "estado"),
        new(
            "/bitacora",
            MS.Ms14Auditoria,
            "/v1/bitacora",
            Quien.Proteccion,
            "entidad",
            "id",
            "desde",
            "hasta",
            "despuesDe"
        ),
        new("/bitacora/verificacion", MS.Ms14Auditoria, "/v1/bitacora/verificacion", Quien.Proteccion),
        new(
            "/recorrido/{lead:guid}",
            MS.Ms14Auditoria,
            "/v1/leads/{lead}/recorrido",
            [RolesPanel.ProteccionDatos, RolesPanel.JefeComercial]
        ),
        new(
            "/embudo",
            MS.Ms14Auditoria,
            "/v1/embudo",
            [RolesPanel.JefeComercial, RolesPanel.Marketing, RolesPanel.ProteccionDatos],
            "desde",
            "hasta"
        ),
    ];

    public static readonly IReadOnlyDictionary<string, Publicacion> Publicaciones = Enum.GetValues<TipoPublicacion>()
        .ToDictionary(
            t => ValorCls.De(t),
            t =>
                t switch
                {
                    TipoPublicacion.Catalogo => new Publicacion(
                        MS.Ms08Catalogo,
                        "/v1/lineas-credito",
                        [RolesPanel.ProductosCredito]
                    ),
                    TipoPublicacion.Precalificacion => new(
                        MS.Ms09Precalificacion,
                        "/v1/reglas-precalificacion/vigente",
                        [RolesPanel.ComiteCredito]
                    ),
                    TipoPublicacion.Prioridad => new(MS.Ms11Entrega, "/v1/reglas-prioridad/vigente", Quien.JefeOAdmin),
                    TipoPublicacion.Enrutamiento => new(
                        MS.Ms12Asignacion,
                        "/v1/reglas-enrutamiento/vigente",
                        Quien.JefeOAdmin
                    ),
                    _ => new(MS.Ms02Conversacion, "/v1/plantillas/vigentes", [RolesPanel.Administrador]),
                }
        );

    public static IEndpointRouteBuilder MapLecturas(this IEndpointRouteBuilder rutas)
    {
        foreach (var lectura in Directas)
        {
            rutas
                .MapGet(Base + lectura.Ruta, (HttpContext http, Servicios s) => DirectaAsync(lectura, http, s))
                .RequireAuthorization(p => p.RequireRole(lectura.Roles));
        }

        rutas.MapGet(Base + "/leads", LeadsAsync).RequireAuthorization(p => p.RequireRole(Quien.AsesorOJefe));
        rutas.MapGet(Base + "/leads/{id:guid}", LeadAsync).RequireAuthorization(p => p.RequireRole(Quien.AsesorOJefe));
        rutas
            .MapGet(Base + "/configuracion/{tipo}", ConfiguracionAsync)
            .RequireAuthorization(p => p.RequireRole([.. Publicaciones.Values.SelectMany(v => v.Roles).Distinct()]));
        return rutas;
    }

    private static async Task<IResult> DirectaAsync(Lectura lectura, HttpContext http, Servicios servicios)
    {
        var destino = lectura.Destino;
        foreach (var (nombre, valor) in http.Request.RouteValues)
        {
            var texto = Convert.ToString(valor, System.Globalization.CultureInfo.InvariantCulture);
            if (!Rutas.Segmento(texto))
            {
                return Results.NotFound();
            }

            destino = destino.Replace($"{{{nombre}}}", Uri.EscapeDataString(texto!), StringComparison.Ordinal);
        }

        var consulta = lectura
            .Consulta.SelectMany(n => http.Request.Query[n], (n, v) => $"{n}={Uri.EscapeDataString(v ?? string.Empty)}")
            .ToList();
        if (consulta.Count > 0)
        {
            destino += "?" + string.Join('&', consulta);
        }

        var r = await servicios
            .LeerAsync(lectura.Servicio, destino, http.Autorizacion(), http.RequestAborted)
            .ConfigureAwait(false);
        return r.Ok ? Results.Json(Enmascarado.Aplicar(r.Cuerpo)) : Rutas.Fallo(r);
    }

    private static async Task<IResult> ConfiguracionAsync(string tipo, HttpContext http, Servicios servicios)
    {
        if (!Publicaciones.TryGetValue(tipo, out var publicacion))
        {
            return ResultadosHttp.Problema(Error.NoEncontrado("BFF.TIPO_DESCONOCIDO", "No existe esa configuración."));
        }

        if (!publicacion.Roles.Any(rol => http.User.HasClaim(ClaimsJuly.Rol, rol)))
        {
            return Results.Forbid();
        }

        var r = await servicios
            .LeerAsync(publicacion.Servicio, publicacion.Destino, http.Autorizacion(), http.RequestAborted)
            .ConfigureAwait(false);
        if (!r.Ok)
        {
            return Rutas.Fallo(r);
        }

        // Las tres plantillas salen de la misma lectura de MS-02.
        return publicacion.Servicio == MS.Ms02Conversacion && r.Cuerpo is JsonArray plantillas
            ? Results.Json(plantillas.Where(p => (string?)p?["tipo"] == tipo).Select(p => p!.DeepClone()))
            : Results.Json(r.Cuerpo);
    }

    private static async Task<IResult> LeadsAsync(HttpContext http, Servicios servicios)
    {
        var consulta = Quien
            .FiltrosDeLeads.SelectMany(
                n => http.Request.Query[n],
                (n, v) => $"{n}={Uri.EscapeDataString(v ?? string.Empty)}"
            )
            .ToList();
        var ruta = "/v1/leads" + (consulta.Count > 0 ? "?" + string.Join('&', consulta) : string.Empty);
        var r = await servicios
            .LeerAsync(MS.Ms05Leads, ruta, http.Autorizacion(), http.RequestAborted)
            .ConfigureAwait(false);
        if (!r.Ok || r.Cuerpo is not JsonArray leads)
        {
            return Rutas.Fallo(r);
        }

        List<string> faltan = [];
        var asignaciones = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        if (leads.Count > 0)
        {
            // Una sola lectura por lote para toda la página.
            var ids = string.Join('&', leads.Select(l => $"lead={(string?)l!["idLead"]}"));
            var a = await servicios
                .LeerAsync(MS.Ms12Asignacion, $"/v1/asignaciones?{ids}", http.Autorizacion(), http.RequestAborted)
                .ConfigureAwait(false);
            if (a.Ok && a.Cuerpo is JsonArray filas)
            {
                foreach (var fila in filas)
                {
                    asignaciones[(string)fila!["idLead"]!] = fila;
                }
            }
            else
            {
                faltan.Add("asignaciones");
            }
        }

        var jefe = http.User.IsInRole(RolesPanel.JefeComercial);
        var salida = new JsonArray();
        foreach (var lead in leads.Select(l => (JsonObject)l!.DeepClone()))
        {
            var suyo = EsSuyo(http.User, lead);
            lead["asignacion"] = asignaciones.GetValueOrDefault((string)lead["idLead"]!)?.DeepClone();
            salida.Add(suyo ? lead : Enmascarado.Aplicar(lead, veMotivoCierre: jefe));
        }

        return Results.Json(new JsonObject { ["leads"] = salida, ["faltan"] = Lista(faltan) });
    }

    private static async Task<IResult> LeadAsync(Guid id, HttpContext http, Servicios servicios)
    {
        var autorizacion = http.Autorizacion();
        var cancelacion = http.RequestAborted;
        var asesor = http.User.IsInRole(RolesPanel.Asesor);
        Task<Respuesta> Leer(string servicio, string ruta) =>
            servicios.LeerAsync(servicio, ruta, autorizacion, cancelacion);

        // Cada parte solo se pide si el servicio se la da a ese rol.
        var principal = Leer(MS.Ms05Leads, $"/v1/leads/{id}");
        var partes = new List<(string Nombre, Task<Respuesta?> Lectura)>
        {
            ("ficha", Opcional(Leer(MS.Ms11Entrega, $"/v1/fichas/{id}"))),
            ("asignacion", Opcional(Leer(MS.Ms12Asignacion, $"/v1/asignaciones?lead={id}"))),
        };
        if (asesor)
        {
            partes.Add(("citas", Opcional(Leer(MS.Ms10Agenda, $"/v1/citas?lead={id}"))));
            partes.Add(("solicitud", Opcional(Leer(MS.Ms06Solicitud, $"/v1/solicitudes/revision?lead={id}"))));
            partes.Add(("conversacion", HistorialAsync()));
        }

        async Task<Respuesta?> HistorialAsync()
        {
            var r = await principal.ConfigureAwait(false);
            return r.Ok
                ? await Leer(MS.Ms02Conversacion, $"/v1/conversaciones/{(string?)r.Cuerpo!["idConversacion"]}")
                    .ConfigureAwait(false)
                : null;
        }

        var lead = await principal.ConfigureAwait(false);
        await Task.WhenAll(partes.Select(p => p.Lectura)).ConfigureAwait(false);
        if (!lead.Ok || lead.Cuerpo is not JsonObject datos)
        {
            return Rutas.Fallo(lead);
        }

        var suyo = EsSuyo(http.User, datos);
        List<string> faltan = [];
        var jefe = http.User.IsInRole(RolesPanel.JefeComercial);
        var salida = new JsonObject
        {
            ["lead"] = suyo ? datos.DeepClone() : Enmascarado.Aplicar(datos.DeepClone(), jefe),
        };
        foreach (var (nombre, lectura) in partes)
        {
            var r = await lectura.ConfigureAwait(false);
            var parte = r is { Ok: true } ? r.Cuerpo : null;

            // 404: la parte todavía no existe; cualquier otro fallo: la respuesta dice cuál falta.
            if (r is { Ok: false, Estado: not StatusCodes.Status404NotFound })
            {
                faltan.Add(nombre);
            }

            // Estas dos se piden como lista filtrada por el lead.
            if (nombre is "asignacion" or "solicitud")
            {
                parte = (parte as JsonArray)?.FirstOrDefault()?.DeepClone();
            }

            // Solo el asesor asignado ve completo lo que July capturó del prospecto. El historial se enmascara siempre.
            salida[nombre] = suyo && nombre == "ficha" ? parte : Enmascarado.Aplicar(parte);
        }

        salida["faltan"] = Lista(faltan);
        return Results.Json(salida);
    }

    private static async Task<Respuesta?> Opcional(Task<Respuesta> lectura) => await lectura.ConfigureAwait(false);

    private static bool EsSuyo(ClaimsPrincipal usuario, JsonObject lead) =>
        usuario.IsInRole(RolesPanel.Asesor)
        && Guid.TryParse(usuario.FindFirst("sub")?.Value, out var sub)
        && Guid.TryParse((string?)lead["idAsesor"], out var asesor)
        && sub == asesor;

    private static JsonArray Lista(IEnumerable<string> textos) => [.. textos.Select(t => JsonValue.Create(t))];

    // Aparte: los campos públicos los usan al inicializarse.
    private static class Quien
    {
        public static readonly string[] Asesor = [RolesPanel.Asesor];
        public static readonly string[] Jefe = [RolesPanel.JefeComercial];
        public static readonly string[] AsesorOJefe = [RolesPanel.Asesor, RolesPanel.JefeComercial];
        public static readonly string[] JefeOAdmin = [RolesPanel.JefeComercial, RolesPanel.Administrador];
        public static readonly string[] ComiteOAsesor = [RolesPanel.ComiteCredito, RolesPanel.Asesor];
        public static readonly string[] Proteccion = [RolesPanel.ProteccionDatos];
        public static readonly string[] FiltrosDeLeads = ["estado", "asesor", "despuesDe"];
    }
}
