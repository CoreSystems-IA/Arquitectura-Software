using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Shared.Extensions;
using July.Services.Solicitudes.TestShared;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Solicitudes.EndToEndTests;

/// <summary>La API de MS-06 con dobles en sus puertos.</summary>
public sealed class SolicitudApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms06-solicitud";
    private const string Ruta = "/v1/solicitudes";

    private readonly PublicadorEnMemoria _publicador = new();
    private readonly ProspectosFalso _prospectos = new();
    private readonly CatalogoFalso _lineas = new();
    private readonly SimulacionesFalso _simulaciones = new();
    private RepositorioEnMemoria _repositorio = null!;
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _repositorio = new(_publicador);
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddSolicitudCasosDeUso();
                builder.Services.AddSingleton<ISolicitudRepositorio>(_repositorio);
                builder.Services.AddSingleton<IProspectos>(_prospectos);
                builder.Services.AddSingleton<ICatalogoLineas>(_lineas);
                builder.Services.AddSingleton<ISimulaciones>(_simulaciones);
                builder.Services.AddSingleton<IEventPublisher>(_publicador);
            },
            app =>
            {
                app.MapSolicitudEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        Como("ms02-conversacion");
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task El_recorrido_completo_cumple_el_contrato()
    {
        var id = Guid.NewGuid();
        var alta = new
        {
            idSolicitud = id,
            idLead = Guid.NewGuid(),
            idProspecto = Guid.NewGuid(),
            linea = "MICRO",
        };
        var abierta = await LeerAsync(await EnviarAsync(HttpMethod.Post, Ruta, alta));
        var repetida = await LeerAsync(await EnviarAsync(HttpMethod.Post, Ruta, alta));
        var pendiente = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}/campo-pendiente"));

        var registro = await LeerAsync(
            await RegistrarAsync(
                id,
                ("MONTO", "$5.000"),
                ("PLAZO", "2 años"),
                ("DESTINO", "Capital"),
                ("INGRESOS_MENSUALES", "mucho"),
                ("ACTIVIDAD_ECONOMICA", "Tienda")
            )
        );
        await LeerAsync(await RegistrarAsync(id, ("INGRESOS_MENSUALES", "1400")));
        var completa = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}/campo-pendiente"));
        var resumen = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}/resumen"));
        var confirmada = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Ruta}/{id}/confirmacion"));
        await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Ruta}/{id}/confirmacion"));
        var simulacion = Guid.NewGuid();
        _simulaciones.Filas[simulacion] = new(id, "MICRO");
        var elegida = await LeerAsync(
            await EnviarAsync(HttpMethod.Put, $"{Ruta}/{id}/simulacion-elegida", new { idSimulacion = simulacion })
        );
        var cambio = await LeerAsync(
            await EnviarAsync(HttpMethod.Put, $"{Ruta}/{id}/linea", new { linea = "VIVIENDA" })
        );
        var leida = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}"));

        repetida.GetRawText().Should().Be(abierta.GetRawText());
        abierta.GetProperty("estado").GetString().Should().Be("EN_CAPTURA");
        pendiente.GetProperty("campoPendiente").GetString().Should().Be("MONTO");
        registro.GetProperty("campoPendiente").GetString().Should().Be("INGRESOS_MENSUALES");
        registro.GetProperty("errores")[0].GetProperty("campo").GetString().Should().Be("INGRESOS_MENSUALES");
        registro.GetProperty("errores")[0].GetProperty("motivo").GetString().Should().Contain("ingresos");
        completa.GetProperty("campoPendiente").ValueKind.Should().Be(JsonValueKind.Null);
        resumen.GetProperty("resumen").GetString().Should().Contain("Monto: 5.000,00 USD");
        confirmada.GetProperty("estado").GetString().Should().Be("CONFIRMADA");
        cambio.GetProperty("motivo").GetString().Should().Be("Monto fuera de Vivienda.");
        elegida.GetProperty("idSimulacionElegida").GetGuid().Should().Be(simulacion);
        leida.GetProperty("idSimulacionElegida").ValueKind.Should().Be(JsonValueKind.Null);
        leida.GetRawText().Should().Be(cambio.GetProperty("solicitud").GetRawText());
        leida
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo(
                "idSolicitud",
                "idLead",
                "idProspecto",
                "linea",
                "monto",
                "plazo",
                "destino",
                "ingresosMensuales",
                "ingresosOrigen",
                "actividadEconomica",
                "actividadOrigen",
                "estado",
                "creadaEn",
                "idSimulacionElegida",
                "simulacionElegidaEn",
                "resultado",
                "capacidadPago",
                "resultadoCondicionado",
                "factores",
                "versionReglas",
                "precalificadoEn",
                "numeroCasoRevision"
            );
        leida.GetProperty("ingresosOrigen").GetString().Should().Be("DECLARADO");
        _publicador.Eventos.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("POST", "", "{}")]
    [InlineData("POST", "", "{mal")]
    [InlineData("POST", "", "null")]
    [InlineData("PUT", "/datos", "{}")]
    [InlineData("PUT", "/datos", "{\"datos\":[{\"campo\":\"CEDULA\",\"valor\":\"0100000009\"}]}")]
    [InlineData("PUT", "/datos", "{\"datos\":[{\"campo\":\"OTRO\",\"valor\":\"1\"}]}")]
    [InlineData("PUT", "/datos", "{\"datos\":[{\"campo\":\"MONTO\",\"valor\":5000}]}")]
    [InlineData(
        "PUT",
        "/datos",
        "{\"datos\":[{\"campo\":\"MONTO\",\"valor\":\"1\"},{\"campo\":\"MONTO\",\"valor\":\"2\"}]}"
    )]
    [InlineData("PUT", "/linea", "{}")]
    [InlineData("PUT", "/linea", "null")]
    [InlineData("PUT", "/simulacion-elegida", "{}")]
    [InlineData("PUT", "/simulacion-elegida", "null")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(string metodo, string resto, string cuerpo)
    {
        var ruta = resto.Length == 0 ? Ruta : $"{Ruta}/{Guid.NewGuid()}{resto}";
        using var peticion = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS06.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("GET", "/campo-pendiente")]
    [InlineData("GET", "/resumen")]
    [InlineData("POST", "/confirmacion")]
    public async Task Una_solicitud_que_no_existe_es_404(string metodo, string resto)
    {
        var respuesta = await EnviarAsync(new HttpMethod(metodo), $"{Ruta}/{Guid.NewGuid()}{resto}");

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS06.SOLICITUD_NO_ENCONTRADA", Cancelacion);
    }

    [Fact]
    public async Task Los_conflictos_son_409_Problema()
    {
        var incompleta = Sembrar(Datos.Solicitud());
        var confirmada = await Datos.CompletaAsync();
        confirmada.ActualizarEstado(EstadoSolicitud.Confirmada);
        Sembrar(confirmada);

        await (await EnviarAsync(HttpMethod.Get, $"{Ruta}/{incompleta}/resumen")).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS06.CAPTURA_INCOMPLETA",
            Cancelacion
        );
        await (await RegistrarAsync(confirmada.IdSolicitud, ("MONTO", "600"))).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS06.SOLICITUD_CONFIRMADA",
            Cancelacion
        );
        await (
            await EnviarAsync(HttpMethod.Put, $"{Ruta}/{incompleta}/linea", new { linea = "NADA" })
        ).DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS06.LINEA_NO_VIGENTE", Cancelacion);
    }

    [Theory]
    [InlineData(true, "MS06.CATALOGO_NO_DISPONIBLE")]
    [InlineData(false, "MS06.PROSPECTOS_NO_DISPONIBLE")]
    public async Task Si_MS08_o_MS04_no_responden_es_503_Problema(bool catalogoCaido, string codigo)
    {
        var solicitud = await Datos.CompletaAsync();
        _repositorio.Sembrar(solicitud);
        (_lineas.Caido, _prospectos.Caido) = (catalogoCaido, !catalogoCaido);
        var ruta = $"{Ruta}/{solicitud.IdSolicitud}";

        var resumen = await EnviarAsync(HttpMethod.Get, ruta + "/resumen");
        var datos = await RegistrarAsync(solicitud.IdSolicitud, ("MONTO", "600"));

        await resumen.DebeSerProblemaAsync(HttpStatusCode.ServiceUnavailable, codigo, Cancelacion);
        await datos.DebeSerProblemaAsync(HttpStatusCode.ServiceUnavailable, codigo, Cancelacion);
        _repositorio.Filas[solicitud.IdSolicitud].Monto.Should().Be(5000m);
    }

    [Theory]
    [InlineData("POST", "")]
    [InlineData("GET", "/{id}")]
    [InlineData("GET", "/{id}/campo-pendiente")]
    [InlineData("GET", "/{id}/resumen")]
    [InlineData("PUT", "/{id}/datos")]
    [InlineData("POST", "/{id}/confirmacion")]
    [InlineData("PUT", "/{id}/linea")]
    [InlineData("PUT", "/{id}/simulacion-elegida")]
    public async Task Sin_token_es_401_y_otro_servicio_o_rol_es_403(string metodo, string resto)
    {
        var ruta = Ruta + resto.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal);
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms05-leads", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(RolColaborador.Administrador, Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(new HttpMethod(metodo), ruta, new { })).StatusCode.Should().Be(esperado);
        }
    }

    [Fact]
    public async Task Pasos_40_a_48_el_asesor_registra_y_envia_y_el_Comite_resuelve()
    {
        var solicitud = await Datos.PrecalificadaAsync();
        var asesor = Guid.NewGuid();
        var ruta = $"{Ruta}/{Sembrar(solicitud)}";
        _repositorio.Agregar(Models.AsesorLead.Nuevo(solicitud.IdLead, asesor, DateTimeOffset.UtcNow));

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia));
        var ajeno = await EnviarAsync(HttpMethod.Post, $"{ruta}/documentos", new { documento = "Cédula" });
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var vacio = await EnviarAsync(HttpMethod.Post, $"{ruta}/documentos", new { documento = string.Empty });
        var con = await LeerAsync(
            await EnviarAsync(HttpMethod.Post, $"{ruta}/documentos", new { documento = "Cédula" })
        );
        var enviada = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{ruta}/resolucion/envio"));
        _api.Autenticar(TokensPrueba.Para(RolColaborador.ComiteCredito, Audiencia));
        var mala = await EnviarAsync(HttpMethod.Post, $"{ruta}/resolucion", new { estado = "CONFIRMADA" });
        var resuelta = await LeerAsync(
            await EnviarAsync(HttpMethod.Post, $"{ruta}/resolucion", new { estado = "APROBADA" })
        );
        var otra = await EnviarAsync(HttpMethod.Post, $"{ruta}/resolucion", new { estado = "NEGADA" });

        await ajeno.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS06.NO_ES_SU_LEAD", Cancelacion);
        await vacio.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS06.VALIDACION", Cancelacion);
        con.GetProperty("documentos")[0].GetString().Should().Be("Cédula");
        enviada.GetProperty("estado").GetString().Should().Be("EN_RESOLUCION");
        await mala.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS06.VALIDACION", Cancelacion);
        resuelta.GetProperty("estado").GetString().Should().Be("APROBADA");
        await otra.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS06.SOLICITUD_YA_RESUELTA", Cancelacion);
    }

    [Theory]
    [InlineData("/documentos", RolColaborador.Asesor)]
    [InlineData("/resolucion/envio", RolColaborador.Asesor)]
    [InlineData("/resolucion", RolColaborador.ComiteCredito)]
    public async Task El_flujo_3_exige_el_rol_del_panel(string resto, RolColaborador rol)
    {
        var ruta = $"{Ruta}/{Guid.NewGuid()}{resto}";
        var otro = rol == RolColaborador.Asesor ? RolColaborador.ComiteCredito : RolColaborador.Asesor;
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(rol, "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", Audiencia), HttpStatusCode.Forbidden),
            (TokensPrueba.Para(otro, Audiencia), HttpStatusCode.Forbidden),
        ];

        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(HttpMethod.Post, ruta, new { })).StatusCode.Should().Be(esperado);
        }
    }

    [Fact]
    public async Task Elegir_responde_404_409_y_503()
    {
        var confirmada = await Datos.CompletaAsync();
        confirmada.ActualizarEstado(EstadoSolicitud.Confirmada);
        var id = Sembrar(confirmada);
        var abierta = Sembrar(Datos.Solicitud());
        Task<HttpResponseMessage> Elegir(Guid solicitud) =>
            EnviarAsync(
                HttpMethod.Put,
                $"{Ruta}/{solicitud}/simulacion-elegida",
                new { idSimulacion = Guid.NewGuid() }
            );

        await (await Elegir(Guid.NewGuid())).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS06.SOLICITUD_NO_ENCONTRADA",
            Cancelacion
        );
        await (await Elegir(abierta)).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS06.SOLICITUD_SIN_CONFIRMAR",
            Cancelacion
        );
        await (await Elegir(id)).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS06.SIMULACION_NO_VALIDA",
            Cancelacion
        );
        _simulaciones.Caido = true;
        await (await Elegir(id)).DebeSerProblemaAsync(
            HttpStatusCode.ServiceUnavailable,
            "MS06.SIMULACIONES_NO_DISPONIBLE",
            Cancelacion
        );
    }

    [Theory]
    [InlineData("ms09-precalificacion")]
    [InlineData("ms11-entrega")]
    public async Task MS09_y_MS11_solo_pueden_leer_la_solicitud(string servicio)
    {
        var id = Sembrar(Datos.Solicitud());
        Como(servicio);

        (await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await EnviarAsync(HttpMethod.Get, $"{Ruta}/{id}/resumen")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await EnviarAsync(HttpMethod.Post, $"{Ruta}/{id}/confirmacion"))
            .StatusCode.Should()
            .Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task La_lectura_de_colaboradores_cumple_el_rol_y_no_lleva_datos_del_prospecto()
    {
        var confirmada = await Datos.PrecalificadaAsync();
        var enResolucion = await Datos.PrecalificadaAsync();
        enResolucion.RegistrarDocumento("Cédula", Guid.NewGuid(), DateTimeOffset.UtcNow);
        enResolucion.ActualizarEstado(EstadoSolicitud.EnResolucion);
        Sembrar(confirmada);
        Sembrar(enResolucion);
        var asesor = Guid.NewGuid();
        _repositorio.Agregar(Models.AsesorLead.Nuevo(confirmada.IdLead, asesor, DateTimeOffset.UtcNow));
        var revision = $"{Ruta}/revision";

        _api.Autenticar(TokensPrueba.Para(RolColaborador.ComiteCredito, Audiencia));
        var cola = await (await EnviarAsync(HttpMethod.Get, revision)).Content.ReadAsStringAsync(Cancelacion);
        var oculta = await EnviarAsync(HttpMethod.Get, $"{Ruta}/{confirmada.IdSolicitud}/revision");
        var sinResolver = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{revision}?estado=CONFIRMADA"));
        var mala = await EnviarAsync(HttpMethod.Get, $"{revision}?estado=OTRO");
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var suyas = await LeerAsync(await EnviarAsync(HttpMethod.Get, revision));
        var porLead = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{revision}?lead={confirmada.IdLead}"));
        var ajenaPorLead = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{revision}?lead={enResolucion.IdLead}"));
        var ajena = await EnviarAsync(HttpMethod.Get, $"{Ruta}/{enResolucion.IdSolicitud}/revision");
        var una = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Ruta}/{confirmada.IdSolicitud}/revision"));

        Ids(JsonDocument.Parse(cola).RootElement).Should().Equal(enResolucion.IdSolicitud);
        cola.Should().NotContain("cedula").And.NotContain("telefono").And.NotContain("correo");
        cola.Should().NotContain("nombres").And.NotContain("destino").And.NotContain("idProspecto");
        await oculta.DebeSerProblemaAsync(HttpStatusCode.NotFound, "MS06.SOLICITUD_NO_ENCONTRADA", Cancelacion);
        sinResolver.GetArrayLength().Should().Be(0);
        await mala.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS06.VALIDACION", Cancelacion);
        Ids(suyas).Should().Equal(confirmada.IdSolicitud);
        Ids(porLead).Should().Equal(confirmada.IdSolicitud);
        ajenaPorLead.GetArrayLength().Should().Be(0);
        ajena.StatusCode.Should().Be(HttpStatusCode.NotFound);
        una.GetProperty("capacidadPago").GetDecimal().Should().Be(210m);

        static IEnumerable<Guid> Ids(JsonElement lista) =>
            [.. lista.EnumerateArray().Select(s => s.GetProperty("idSolicitud").GetGuid())];
    }

    [Theory]
    [InlineData("/revision")]
    [InlineData("/11111111-1111-1111-1111-111111111111/revision")]
    public async Task La_lectura_de_colaboradores_es_401_sin_token_y_403_a_otros(string resto)
    {
        (string?, HttpStatusCode)[] casos =
        [
            (null, HttpStatusCode.Unauthorized),
            (TokensPrueba.Para(RolColaborador.ComiteCredito, "otra"), HttpStatusCode.Unauthorized),
            (TokensPrueba.ParaServicio("ms02-conversacion", Audiencia), HttpStatusCode.Forbidden),
            .. Enum.GetValues<RolColaborador>()
                .Where(r => r is not (RolColaborador.Asesor or RolColaborador.ComiteCredito))
                .Select(r => ((string?)TokensPrueba.Para(r, Audiencia), HttpStatusCode.Forbidden)),
        ];
        foreach (var (token, esperado) in casos)
        {
            _api.Autenticar(token);
            (await EnviarAsync(HttpMethod.Get, Ruta + resto)).StatusCode.Should().Be(esperado);
        }
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private Guid Sembrar(Models.SolicitudCredito solicitud)
    {
        _repositorio.Sembrar(solicitud);
        return solicitud.IdSolicitud;
    }

    private void Como(string servicio) => _api.Autenticar(TokensPrueba.ParaServicio(servicio, Audiencia));

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);

    private Task<HttpResponseMessage> RegistrarAsync(Guid id, params (string Campo, string Valor)[] datos) =>
        EnviarAsync(
            HttpMethod.Put,
            $"{Ruta}/{id}/datos",
            new { datos = datos.Select(d => new { campo = d.Campo, valor = d.Valor }) }
        );
}
