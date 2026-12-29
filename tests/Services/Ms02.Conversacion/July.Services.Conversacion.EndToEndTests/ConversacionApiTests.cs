using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Security.Cifrado;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Conversaciones.EndToEndTests;

/// <summary>La API del panel de MS-02 con dobles en sus puertos.</summary>
public sealed class ConversacionApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms02-conversacion";

    private readonly ConversacionesEnMemoria _repositorio = new();
    private readonly PlantillasEnMemoria _plantillas = new();
    private readonly PublicadorEnMemoria _publicador = new();
    private readonly ParametrosEnMemoria _parametros = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddConversacionCasosDeUso();
                builder.Services.AddSingleton(Datos.Cifrador);
                builder.Services.AddSingleton<IConversacionRepositorio>(_repositorio);
                builder.Services.AddSingleton<IPlantillaRepositorio>(_plantillas);
                builder.Services.AddSingleton<IParametroRepositorio>(_parametros);
                builder.Services.AddSingleton<IProspectos>(new ProspectosDoble());
                builder.Services.AddSingleton<IEventPublisher>(_publicador);
            },
            app =>
            {
                app.MapConversacionEndpoints();
                app.MapDefaultEndpoints();
            }
        );
        Como(RolColaborador.Asesor);
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task El_asesor_ve_acepta_y_escribe_sin_recibir_telefono_ni_cedula()
    {
        var c = Sembrar();
        var ruta = $"/v1/conversaciones/{c.IdConversacion}";

        var vista = await EnviarAsync(HttpMethod.Get, ruta);
        var aceptada = await EnviarAsync(HttpMethod.Post, $"{ruta}/aceptacion");
        var enviado = await EnviarAsync(
            HttpMethod.Post,
            $"{ruta}/mensajes",
            new { idMensaje = Guid.NewGuid(), contenido = "Buenos días" }
        );

        vista.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = await vista.Content.ReadAsStringAsync(Cancelacion);
        texto.Should().NotContain(Datos.Telefono).And.NotContain("telefono").And.NotContain("cedula");
        var cuerpo = JsonDocument.Parse(texto).RootElement;
        cuerpo.GetProperty("ficha").GetProperty("linea").GetString().Should().Be("MICRO");
        cuerpo.GetProperty("historial")[0].GetProperty("emisor").GetString().Should().Be("PROSPECTO");
        (await aceptada.Content.ReadFromJsonAsync<JsonElement>(Cancelacion))
            .GetProperty("estado")
            .GetString()
            .Should()
            .Be("DERIVADA");
        var mensaje = await enviado.Content.ReadAsStringAsync(Cancelacion);
        enviado.StatusCode.Should().Be(HttpStatusCode.OK);
        mensaje.Should().Contain("ASESOR").And.NotContain(Datos.Telefono);
        _publicador.Enviados.Single().TelefonoCifrado.Should().NotContain(Datos.Telefono);
    }

    [Fact]
    public async Task Otro_asesor_recibe_409_al_aceptar_y_404_al_ver_o_escribir()
    {
        var c = Sembrar();
        var ruta = $"/v1/conversaciones/{c.IdConversacion}";
        await EnviarAsync(HttpMethod.Post, $"{ruta}/aceptacion");
        Como(RolColaborador.Asesor);

        await (await EnviarAsync(HttpMethod.Post, $"{ruta}/aceptacion")).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS02.CONVERSACION_NO_DERIVADA",
            Cancelacion
        );
        foreach (
            var respuesta in new[]
            {
                await EnviarAsync(HttpMethod.Get, ruta),
                await EnviarAsync(
                    HttpMethod.Post,
                    $"{ruta}/mensajes",
                    new { idMensaje = Guid.NewGuid(), contenido = "hola" }
                ),
            }
        )
        {
            await respuesta.DebeSerProblemaAsync(
                HttpStatusCode.NotFound,
                "MS02.CONVERSACION_NO_ENCONTRADA",
                Cancelacion
            );
        }
    }

    [Fact]
    public async Task Repetir_el_mensaje_responde_200_y_lo_envia_una_sola_vez()
    {
        var c = Sembrar();
        var ruta = $"/v1/conversaciones/{c.IdConversacion}";
        await EnviarAsync(HttpMethod.Post, $"{ruta}/aceptacion");
        var cuerpo = new { idMensaje = Guid.NewGuid(), contenido = "Buenos días" };

        foreach (var _ in new[] { 1, 2 })
        {
            var respuesta = await EnviarAsync(HttpMethod.Post, $"{ruta}/mensajes", cuerpo);

            respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
            (await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion))
                .GetProperty("idMensaje")
                .GetGuid()
                .Should()
                .Be(cuerpo.idMensaje);
        }

        _publicador.Enviados.Should().ContainSingle();
    }

    [Fact]
    public async Task El_Administrador_publica_y_consulta_las_vigentes()
    {
        Como(RolColaborador.Administrador);
        var cuerpo = new
        {
            tipo = "PREGUNTA_FRECUENTE",
            clave = "horario",
            version = "v3",
            texto = "De 8 a 17.",
        };

        var publicada = await EnviarAsync(HttpMethod.Post, "/v1/plantillas", cuerpo);
        var vigentes = await EnviarAsync(HttpMethod.Get, "/v1/plantillas/vigentes");
        _plantillas.VersionRepetida = true;
        var repetida = await EnviarAsync(HttpMethod.Post, "/v1/plantillas", cuerpo);

        publicada.StatusCode.Should().Be(HttpStatusCode.OK);
        (await vigentes.Content.ReadAsStringAsync(Cancelacion)).Should().Contain("PREGUNTA_FRECUENTE");
        await repetida.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS02.VERSION_EXISTENTE", Cancelacion);
    }

    [Fact]
    public async Task Publicar_con_un_sub_que_no_es_un_colaborador_es_403_y_no_guarda()
    {
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Administrador, Audiencia, sujeto: "no-es-un-guid"));
        var antes = _plantillas.Plantillas.Count;

        var respuesta = await EnviarAsync(
            HttpMethod.Post,
            "/v1/plantillas",
            new
            {
                tipo = "PREGUNTA_FRECUENTE",
                clave = "horario",
                version = "v3",
                texto = "De 8 a 17.",
            }
        );

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS02.SIN_COLABORADOR", Cancelacion);
        _plantillas.Plantillas.Should().HaveCount(antes);
    }

    [Theory]
    [InlineData("/v1/plantillas", "{}", RolColaborador.Administrador)]
    [InlineData("/v1/parametros", "{}", RolColaborador.Administrador)]
    [InlineData(
        "/v1/parametros",
        "{\"idParametro\":\"11111111-1111-1111-1111-111111111111\",\"clave\":\"tasaConsumo\",\"valor\":\"15,60\"}",
        RolColaborador.Administrador
    )]
    [InlineData(
        "/v1/plantillas",
        "{\"tipo\":\"AVISO_PRIVACIDAD\",\"version\":\"v9\",\"texto\":\"Plazo {dias} días.\"}",
        RolColaborador.Administrador
    )]
    [InlineData("/v1/plantillas", "{mal", RolColaborador.Administrador)]
    [InlineData("/v1/plantillas", "{\"tipo\":\"OTRO\"}", RolColaborador.Administrador)]
    [InlineData("/v1/conversaciones/11111111-1111-1111-1111-111111111111/mensajes", "{}", RolColaborador.Asesor)]
    [InlineData(
        "/v1/conversaciones/11111111-1111-1111-1111-111111111111/mensajes",
        "{\"contenido\":\"hola\"}",
        RolColaborador.Asesor
    )]
    public async Task Una_peticion_no_valida_es_400(string ruta, string cuerpo, RolColaborador rol)
    {
        Como(rol);
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var respuesta = await _api.Cliente.PostAsync(new Uri(ruta, UriKind.Relative), contenido, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS02.VALIDACION", Cancelacion);
    }

    [Fact]
    public async Task Sin_token_es_401_y_con_otro_rol_403()
    {
        var c = Sembrar();
        var ruta = $"/v1/conversaciones/{c.IdConversacion}";
        (HttpMethod Metodo, string Ruta, RolColaborador Ajeno)[] operaciones =
        [
            (HttpMethod.Get, ruta, RolColaborador.Administrador),
            (HttpMethod.Post, $"{ruta}/aceptacion", RolColaborador.Marketing),
            (HttpMethod.Post, $"{ruta}/mensajes", RolColaborador.JefeComercial),
            (HttpMethod.Post, "/v1/plantillas", RolColaborador.Asesor),
            (HttpMethod.Get, "/v1/plantillas/vigentes", RolColaborador.Asesor),
            (HttpMethod.Get, "/v1/parametros/tasaConsumo", RolColaborador.Asesor),
            (HttpMethod.Post, "/v1/parametros", RolColaborador.ProductosCredito),
            (HttpMethod.Post, $"/v1/parametros/{Guid.Empty}/aprobacion", RolColaborador.Administrador),
            (HttpMethod.Post, $"/v1/parametros/{Guid.Empty}/rechazo", RolColaborador.Administrador),
        ];

        foreach (var (metodo, destino, ajeno) in operaciones)
        {
            _api.Autenticar(null);
            (await EnviarAsync(metodo, destino)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            Como(ajeno);
            (await EnviarAsync(metodo, destino)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            _api.Autenticar(TokensPrueba.ParaServicio("ms12-asignacion", Audiencia));
            (await EnviarAsync(metodo, destino)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        c.Estado.Should().Be(EstadoConversacion.Activa);
    }

    [Fact]
    public async Task Proponer_aprobar_y_rechazar_por_la_API()
    {
        var admin = Guid.NewGuid();
        var (primera, segunda) = (Guid.NewGuid(), Guid.NewGuid());
        const string ruta = "/v1/parametros";

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Administrador, Audiencia, sujeto: admin.ToString()));
        var propuesta = await EnviarAsync(
            HttpMethod.Post,
            ruta,
            new
            {
                idParametro = primera,
                clave = "tasaConsumo",
                valor = "16",
            }
        );
        await EnviarAsync(
            HttpMethod.Post,
            ruta,
            new
            {
                idParametro = segunda,
                clave = "tasaConsumo",
                valor = "15.60",
            }
        );

        // C2: la misma persona, aunque tenga también el rol del área.
        _api.Autenticar(TokensPrueba.Para(RolColaborador.ProductosCredito, Audiencia, sujeto: admin.ToString()));
        await (await EnviarAsync(HttpMethod.Post, $"{ruta}/{primera}/aprobacion")).DebeSerProblemaAsync(
            HttpStatusCode.Forbidden,
            "MS02.MISMA_PERSONA",
            Cancelacion
        );
        Como(RolColaborador.ProductosCredito);
        var aprobada = await EnviarAsync(HttpMethod.Post, $"{ruta}/{primera}/aprobacion");
        var rechazada = await EnviarAsync(HttpMethod.Post, $"{ruta}/{segunda}/rechazo");
        var consulta = await EnviarAsync(HttpMethod.Get, $"{ruta}/tasaConsumo");

        propuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        aprobada.StatusCode.Should().Be(HttpStatusCode.OK);
        rechazada.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await consulta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
        cuerpo.GetProperty("vigente").GetProperty("valor").GetString().Should().Be("16");
        cuerpo.GetProperty("pendientes").GetArrayLength().Should().Be(0);
        await (await EnviarAsync(HttpMethod.Post, $"{ruta}/{segunda}/aprobacion")).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS02.PARAMETRO_NO_ENCONTRADO",
            Cancelacion
        );
        await (await EnviarAsync(HttpMethod.Post, $"{ruta}/{primera}/rechazo")).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS02.PARAMETRO_YA_APROBADO",
            Cancelacion
        );
    }

    [Fact]
    public async Task La_bandeja_trae_las_que_esperan_y_las_suyas_sin_historial()
    {
        var espera = Sembrar();
        var suya = Sembrar();
        await EnviarAsync(HttpMethod.Post, $"/v1/conversaciones/{suya.IdConversacion}/aceptacion");

        var mias = await EnviarAsync(HttpMethod.Get, "/v1/conversaciones");
        Como(RolColaborador.Asesor);
        var deOtro = await EnviarAsync(HttpMethod.Get, "/v1/conversaciones");
        Como(RolColaborador.JefeComercial);
        var deJefe = await EnviarAsync(HttpMethod.Get, "/v1/conversaciones");

        var texto = await mias.Content.ReadAsStringAsync(Cancelacion);
        texto.Should().NotContain("historial").And.NotContain(Datos.Telefono).And.NotContain("necesidad");
        Ids(texto).Should().BeEquivalentTo([espera.IdConversacion, suya.IdConversacion]);
        Ids(await deOtro.Content.ReadAsStringAsync(Cancelacion)).Should().Equal(espera.IdConversacion);
        deJefe.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        static IEnumerable<Guid> Ids(string json) =>
            [
                .. JsonDocument
                    .Parse(json)
                    .RootElement.EnumerateArray()
                    .Select(c => c.GetProperty("idConversacion").GetGuid()),
            ];
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private void Como(RolColaborador rol) => _api.Autenticar(TokensPrueba.Para(rol, Audiencia));

    private Conversacion Sembrar()
    {
        var c = Conversacion.Abrir(Guid.NewGuid(), TipoCanal.Whatsapp, null, DateTimeOffset.UtcNow);
        c.RegistrarMensaje(Mensaje.Crear(Emisor.Prospecto, TipoMensaje.Texto, "hola", DateTimeOffset.UtcNow));
        c.ProponerLinea("MICRO", "Capital");
        c.GuardarAvance(Pasos.Derivada);
        _repositorio.Agregar(c);
        return c;
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);
}
