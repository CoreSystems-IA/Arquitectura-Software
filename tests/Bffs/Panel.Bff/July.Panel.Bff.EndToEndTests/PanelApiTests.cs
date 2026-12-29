using System.Net;
using System.Text.Json;
using July.Panel.Bff.Features.Escrituras;
using July.Panel.Bff.Features.Lecturas;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Routing;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;
using static July.Services.Shared.Enumeraciones.RolColaborador;

namespace July.Panel.Bff.EndToEndTests;

public sealed class PanelApiTests : IAsyncLifetime
{
    private const string Id = "11111111-1111-1111-1111-111111111111";
    private const string Cedula = "0100000009";
    private const string Telefono = "0991112233";
    private const string Correo = "ana@prueba.ec";
    private const string Apellido = "Ficticia";
    private const string Motivo = "motivo-del-asesor";

    private static readonly Guid Asesor1 = new("22222222-2222-2222-2222-222222222222");

    private static readonly RolColaborador[] Todos = Enum.GetValues<RolColaborador>();

    /// <summary>Quién puede leer cada ruta: los roles de su servicio.</summary>
    private static readonly Dictionary<string, RolColaborador[]> Lectores = new()
    {
        ["/conversaciones"] = [Asesor],
        [$"/conversaciones/{Id}"] = [Asesor],
        ["/citas"] = [Asesor, Agencia],
        ["/agencias"] = [Administrador, Agencia],
        ["/solicitudes"] = [ComiteCredito, Asesor],
        [$"/solicitudes/{Id}"] = [ComiteCredito, Asesor],
        ["/avisos"] = Todos,
        ["/parametros/TASA"] = [Administrador, ProductosCredito],
        ["/equipo"] = [JefeComercial, Administrador],
        ["/entregas"] = [JefeComercial],
        ["/bitacora"] = [ProteccionDatos],
        ["/bitacora/verificacion"] = [ProteccionDatos],
        [$"/recorrido/{Id}"] = [ProteccionDatos, JefeComercial],
        ["/embudo"] = [JefeComercial, Marketing, ProteccionDatos],
        ["/leads"] = [Asesor, JefeComercial],
        [$"/leads/{Id}"] = [Asesor, JefeComercial],
        ["/configuracion/BIENVENIDA"] = [Administrador],
        ["/configuracion/MENU"] = [Administrador],
        ["/configuracion/MENU_BASICO"] = [Administrador],
        ["/configuracion/CATALOGO"] = [ProductosCredito],
        ["/configuracion/PRECALIFICACION"] = [ComiteCredito],
        ["/configuracion/PRIORIDAD"] = [JefeComercial, Administrador],
        ["/configuracion/ENRUTAMIENTO"] = [JefeComercial, Administrador],
    };

    private static readonly Dictionary<string, RolColaborador[]> Escritores = new()
    {
        ["POST /plantillas"] = [Administrador],
        ["POST /parametros"] = [Administrador],
        [$"POST /parametros/{Id}/aprobacion"] = [ProductosCredito],
        [$"POST /parametros/{Id}/rechazo"] = [ProductosCredito],
        [$"POST /conversaciones/{Id}/aceptacion"] = [Asesor],
        [$"POST /conversaciones/{Id}/mensajes"] = [Asesor],
        [$"POST /leads/{Id}/cierre"] = [Asesor],
        [$"POST /solicitudes/{Id}/documentos"] = [Asesor],
        [$"POST /solicitudes/{Id}/resolucion/envio"] = [Asesor],
        [$"POST /solicitudes/{Id}/resolucion"] = [ComiteCredito],
        ["POST /lineas-credito"] = [ProductosCredito],
        ["POST /reglas-precalificacion"] = [ComiteCredito],
        ["PUT /agencias/LOJA"] = [Administrador],
        ["POST /agencias/LOJA/horarios"] = [Agencia],
        [$"POST /citas/{Id}/atencion"] = [Agencia],
        [$"PUT /citas/{Id}/recordatorio"] = [Asesor],
        ["POST /reglas-prioridad"] = [JefeComercial],
        [$"POST /entregas/{Id}/reintento"] = [JefeComercial],
        [$"PUT /colaboradores/{Id}"] = [Administrador],
        ["PUT /asesores/yo/disponibilidad"] = [Asesor],
        ["POST /reglas-enrutamiento"] = [JefeComercial],
        [$"POST /asignaciones/{Id}/aceptacion"] = [Asesor],
        [$"POST /asignaciones/{Id}/reasignacion"] = [JefeComercial],
        [$"POST /avisos/{Id}/lectura"] = Todos,
    };

    private PanelEnMemoria _panel = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _panel = await PanelEnMemoria.IniciarAsync();
        _panel.Servicios.Contestar = ConDatosPersonales;
    }

    public ValueTask DisposeAsync() => _panel.DisposeAsync();

    [Fact]
    public void Las_tablas_de_la_prueba_cubren_todas_las_rutas_y_publicaciones()
    {
        Lectores.Should().HaveCount(Lecturas.Directas.Count + 2 + Lecturas.Publicaciones.Count);
        Escritores.Should().HaveCount(Escrituras.Permitidas.Count);
        Lecturas.Publicaciones.Keys.Should().HaveCount(Enum.GetValues<TipoPublicacion>().Length);
    }

    [Fact]
    public async Task Cada_lectura_la_hacen_solo_los_roles_de_su_servicio()
    {
        foreach (var (ruta, permitidos) in Lectores)
        {
            await ComprobarPermisosAsync(HttpMethod.Get, ruta, permitidos);
        }
    }

    [Fact]
    public async Task Cada_escritura_la_hacen_solo_los_roles_de_su_servicio()
    {
        foreach (var (operacion, permitidos) in Escritores)
        {
            var partes = operacion.Split(' ');
            await ComprobarPermisosAsync(new HttpMethod(partes[0]), partes[1], permitidos);
        }
    }

    [Fact]
    public async Task Ningun_rol_salvo_el_asesor_asignado_recibe_un_dato_completo_en_ninguna_ruta()
    {
        // La configuración es contenido que publica la cooperativa, no datos de prospectos.
        var rutas = Lectores
            .Keys.Where(r => !r.StartsWith("/configuracion", StringComparison.Ordinal))
            .Select(r => (HttpMethod.Get, r))
            .Concat(Escritores.Keys.Select(o => (new HttpMethod(o.Split(' ')[0]), o.Split(' ')[1])))
            .ToList();
        var comprobadas = 0;
        foreach (var rol in Todos)
        {
            foreach (var asignado in rol == Asesor ? new[] { false, true } : [false])
            {
                _panel.Api.Autenticar(PanelEnMemoria.Token(rol, asignado ? Asesor1 : null));
                foreach (var (metodo, ruta) in rutas)
                {
                    var respuesta = await EnviarAsync(metodo, ruta);
                    if (respuesta.StatusCode != HttpStatusCode.OK)
                    {
                        continue;
                    }

                    var texto = await respuesta.Content.ReadAsStringAsync(Cancelacion);
                    comprobadas++;
                    var suyo = asignado && (ruta == "/leads" || ruta == $"/leads/{Id}");
                    if (!suyo)
                    {
                        texto
                            .Should()
                            .NotContain(Cedula, $"{rol} en {metodo} {ruta}")
                            .And.NotContain(Telefono)
                            .And.NotContain(Correo)
                            .And.NotContain(Apellido);
                    }

                    if (!suyo && rol != JefeComercial && ruta.StartsWith("/leads", StringComparison.Ordinal))
                    {
                        texto.Should().NotContain(Motivo);
                    }
                }
            }
        }

        comprobadas.Should().BeGreaterThan(50);
    }

    [Fact]
    public async Task El_asesor_asignado_ve_completa_la_ficha_y_el_historial_sigue_enmascarado()
    {
        _panel.Api.Autenticar(PanelEnMemoria.Token(Asesor, Asesor1));

        var cuerpo = await LeerAsync($"/leads/{Id}");

        cuerpo.GetProperty("ficha").GetProperty("cedula").GetString().Should().Be(Cedula);
        cuerpo.GetProperty("ficha").GetProperty("nombres").GetString().Should().Contain(Apellido);
        cuerpo.GetProperty("lead").GetProperty("motivoCierre").GetString().Should().Contain(Motivo);
        cuerpo.GetProperty("conversacion").ToString().Should().NotContain(Cedula).And.NotContain(Telefono);
        cuerpo.GetProperty("faltan").GetArrayLength().Should().Be(0);
        cuerpo.GetProperty("citas").GetArrayLength().Should().Be(1);
        cuerpo.GetProperty("solicitud").GetProperty("idSolicitud").GetString().Should().Be(Id);
        cuerpo.GetProperty("asignacion").GetProperty("idLead").GetString().Should().Be(Id);
        _panel
            .Servicios.Llamadas.Select(l => $"{l.Servicio} {l.Ruta}")
            .Should()
            .BeEquivalentTo(
                $"ms05-leads /v1/leads/{Id}",
                $"ms11-entrega /v1/fichas/{Id}",
                $"ms12-asignacion /v1/asignaciones?lead={Id}",
                $"ms10-agenda /v1/citas?lead={Id}",
                $"ms06-solicitud /v1/solicitudes/revision?lead={Id}",
                $"ms02-conversacion /v1/conversaciones/{Id}"
            );
        _panel.Servicios.Llamadas.Should().OnlyContain(l => l.Autorizacion!.StartsWith("Bearer "));
    }

    [Fact]
    public async Task Al_jefe_no_se_le_pide_lo_que_su_rol_no_puede_leer()
    {
        _panel.Api.Autenticar(PanelEnMemoria.Token(JefeComercial));

        var cuerpo = await LeerAsync($"/leads/{Id}");

        cuerpo.TryGetProperty("conversacion", out _).Should().BeFalse();
        cuerpo.GetProperty("ficha").GetProperty("cedula").GetString().Should().Be("******0009");
        _panel
            .Servicios.Llamadas.Select(l => l.Servicio)
            .Should()
            .BeEquivalentTo("ms05-leads", "ms11-entrega", "ms12-asignacion");
    }

    [Fact]
    public async Task La_lista_de_leads_pide_las_asignaciones_en_una_sola_lectura()
    {
        var (uno, dos) = (Guid.NewGuid(), Guid.NewGuid());
        _panel.Servicios.Contestar = l =>
            l.Servicio == "ms05-leads"
                ? (200, $$"""[{"idLead":"{{uno}}"},{"idLead":"{{dos}}"}]""")
                : (200, $$"""[{"idLead":"{{dos}}","estado":"ASIGNADO"}]""");
        _panel.Api.Autenticar(PanelEnMemoria.Token(JefeComercial));

        var cuerpo = await LeerAsync("/leads?estado=ASIGNADO&otro=1");

        cuerpo.GetProperty("leads")[0].GetProperty("asignacion").ValueKind.Should().Be(JsonValueKind.Null);
        cuerpo
            .GetProperty("leads")[1]
            .GetProperty("asignacion")
            .GetProperty("estado")
            .GetString()
            .Should()
            .Be("ASIGNADO");
        _panel
            .Servicios.Llamadas.Select(l => l.Ruta)
            .Should()
            .Equal("/v1/leads?estado=ASIGNADO", $"/v1/asignaciones?lead={uno}&lead={dos}");
    }

    [Theory]
    [InlineData(401, 401)]
    [InlineData(403, 403)]
    [InlineData(404, 404)]
    [InlineData(400, 400)]
    [InlineData(500, 503)]
    public async Task Si_falla_el_principal_se_conserva_el_4xx_y_lo_demas_es_503(int delServicio, int esperado)
    {
        _panel.Servicios.Contestar = l =>
            l.Servicio == "ms05-leads" ? (delServicio, """{"codigo":"MS05.X"}""") : ConDatosPersonales(l);
        _panel.Api.Autenticar(PanelEnMemoria.Token(JefeComercial));

        foreach (var ruta in new[] { "/leads", $"/leads/{Id}" })
        {
            var respuesta = await EnviarAsync(HttpMethod.Get, ruta);

            respuesta.StatusCode.Should().Be((HttpStatusCode)esperado);
            (await respuesta.Content.ReadAsStringAsync(Cancelacion))
                .Should()
                .Contain(esperado == 503 ? "BFF.NO_DISPONIBLE" : "MS05.X");
        }
    }

    [Fact]
    public async Task Sin_un_secundario_la_respuesta_llega_y_dice_cual_falta()
    {
        _panel.Servicios.Contestar = l =>
            l.Servicio switch
            {
                "ms11-entrega" => (500, null),
                "ms06-solicitud" => (403, null),
                "ms10-agenda" => (404, null),
                _ => ConDatosPersonales(l),
            };
        _panel.Api.Autenticar(PanelEnMemoria.Token(Asesor, Asesor1));

        var cuerpo = await LeerAsync($"/leads/{Id}");

        cuerpo.GetProperty("ficha").ValueKind.Should().Be(JsonValueKind.Null);
        cuerpo.GetProperty("citas").ValueKind.Should().Be(JsonValueKind.Null);
        cuerpo
            .GetProperty("faltan")
            .EnumerateArray()
            .Select(f => f.GetString())
            .Should()
            .BeEquivalentTo("ficha", "solicitud");
    }

    [Fact]
    public async Task Sin_las_asignaciones_la_lista_llega_y_lo_dice()
    {
        _panel.Servicios.Contestar = l => l.Servicio == "ms12-asignacion" ? (500, null) : ConDatosPersonales(l);
        _panel.Api.Autenticar(PanelEnMemoria.Token(JefeComercial));

        var cuerpo = await LeerAsync("/leads");

        cuerpo.GetProperty("leads").GetArrayLength().Should().Be(1);
        cuerpo.GetProperty("faltan")[0].GetString().Should().Be("asignaciones");
    }

    [Fact]
    public async Task Las_tres_plantillas_salen_de_la_misma_lectura_filtradas_por_tipo()
    {
        _panel.Servicios.Contestar = _ => (200, """[{"tipo":"MENU","texto":"a"},{"tipo":"RETOMA","texto":"b"}]""");
        _panel.Api.Autenticar(PanelEnMemoria.Token(Administrador));

        var menu = await LeerAsync("/configuracion/MENU");
        var desconocida = await EnviarAsync(HttpMethod.Get, "/configuracion/OTRA");

        menu.GetArrayLength().Should().Be(1);
        menu[0].GetProperty("texto").GetString().Should().Be("a");
        await desconocida.DebeSerProblemaAsync(HttpStatusCode.NotFound, "BFF.TIPO_DESCONOCIDO", Cancelacion);
    }

    [Fact]
    public async Task Una_escritura_reenvia_cuerpo_estado_y_error_sin_reintentar()
    {
        _panel.Servicios.Contestar = _ => (500, """{"codigo":"MS05.X"}""");
        _panel.Api.Autenticar(PanelEnMemoria.Token(Asesor, Asesor1));

        var fallida = await _panel.Api.EnviarAsync(
            HttpMethod.Post,
            $"/v1/panel/leads/{Id}/cierre",
            new { estado = "PERDIDO" },
            Cancelacion
        );

        fallida.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await fallida.Content.ReadAsStringAsync(Cancelacion)).Should().Contain("MS05.X");
        var llamada = _panel.Servicios.Llamadas.Should().ContainSingle().Subject;
        (llamada.Servicio, llamada.Metodo, llamada.Ruta).Should().Be(("ms05-leads", "POST", $"/v1/leads/{Id}/cierre"));
        llamada.Cuerpo.Should().Be("""{"estado":"PERDIDO"}""");
    }

    [Theory]
    [InlineData("GET", "/prospectos/11111111-1111-1111-1111-111111111111", HttpStatusCode.NotFound)]
    [InlineData("POST", "/citas", HttpStatusCode.MethodNotAllowed)]
    [InlineData("DELETE", "/leads/11111111-1111-1111-1111-111111111111", HttpStatusCode.MethodNotAllowed)]
    [InlineData("PUT", "/agencias/%2E%2E", HttpStatusCode.NotFound)]
    public async Task Nada_fuera_de_la_lista_sale_del_BFF(string metodo, string ruta, HttpStatusCode esperado)
    {
        _panel.Api.Autenticar(PanelEnMemoria.Token(Administrador));

        var respuesta = await EnviarAsync(new HttpMethod(metodo), ruta);

        respuesta.StatusCode.Should().Be(esperado);
        _panel.Servicios.Llamadas.Should().BeEmpty();
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        ((IEndpointRouteBuilder)_panel.Api.App)
            .DataSources.SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/v1", StringComparison.Ordinal))
            .Where(e => !e.RoutePattern.RawText!.StartsWith("/v1/panel/tiempo-real", StringComparison.Ordinal))
            .Select(e =>
                $"{e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} "
                + e.RoutePattern.RawText!.Replace(":guid", string.Empty, StringComparison.Ordinal)
            )
            .Should()
            .BeEquivalentTo(ContratoOpenApi.Operaciones("bff-panel"));

    private static (int Estado, string? Json) ConDatosPersonales(Llamada llamada)
    {
        var dato = JsonSerializer.Serialize(
            new
            {
                idLead = Id,
                idAsesor = Asesor1,
                idConversacion = Id,
                idSolicitud = Id,
                idCita = Id,
                tipo = "MENU",
                nombres = $"Ana {Apellido}",
                cedula = Cedula,
                telefono = Telefono,
                correo = Correo,
                necesidad = $"llámame al {Telefono}",
                motivoCierre = $"{Motivo} {Telefono}",
                historial = new[] { new { contenido = $"soy {Cedula} {Correo}" } },
            }
        );
        var ruta = llamada.Ruta.Split('?')[0];
        var lista =
            llamada.Metodo == "GET"
            && (
                ruta is "/v1/leads" or "/v1/asignaciones" or "/v1/citas" or "/v1/solicitudes/revision" or "/v1/avisos"
                || ruta == "/v1/conversaciones"
            );
        return (200, lista ? $"[{dato}]" : dato);
    }

    private async Task ComprobarPermisosAsync(HttpMethod metodo, string ruta, RolColaborador[] permitidos)
    {
        foreach (var token in new[] { null, TokensPrueba.Para(Asesor, "otra") })
        {
            _panel.Api.Autenticar(token);
            (await EnviarAsync(metodo, ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, ruta);
        }

        _panel.Api.Autenticar(TokensPrueba.ParaServicio("ms02-conversacion", PanelEnMemoria.Audiencia));
        (await EnviarAsync(metodo, ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden, ruta);
        foreach (var rol in Todos)
        {
            _panel.Api.Autenticar(PanelEnMemoria.Token(rol, Asesor1, "LOJA"));
            var esperado = permitidos.Contains(rol) ? HttpStatusCode.OK : HttpStatusCode.Forbidden;
            (await EnviarAsync(metodo, ruta)).StatusCode.Should().Be(esperado, $"{rol} en {metodo} {ruta}");
        }
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta) =>
        _panel.Api.EnviarAsync(metodo, "/v1/panel" + ruta, metodo == HttpMethod.Get ? null : new { }, Cancelacion);

    private async Task<JsonElement> LeerAsync(string ruta)
    {
        var respuesta = await EnviarAsync(HttpMethod.Get, ruta);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(Cancelacion)).RootElement;
    }
}
