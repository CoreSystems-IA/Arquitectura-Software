using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Shared.Extensions;
using July.Services.Agenda.TestShared;
using July.Services.Shared.Enumeraciones;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;

namespace July.Services.Agenda.EndToEndTests;

/// <summary>La API de MS-10 con dobles en sus puertos.</summary>
public sealed class AgendaApiTests : IAsyncLifetime
{
    private const string Audiencia = "ms10-agenda";
    private const string Agencias = "/v1/agencias";
    private const string Horarios = "/v1/agencias/LOJA/horarios";
    private const string Citas = "/v1/citas";

    private static readonly string[] Publicados = ["2027-01-05T10:00:00-05:00", "2027-01-06T15:00:00Z"];

    private readonly AgendaEnMemoria _agenda = new();
    private ApiEnMemoria _api = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiEnMemoria.IniciarAsync(
            Audiencia,
            builder =>
            {
                builder.AddServiceDefaults();
                builder.Services.AddSingleton<TimeProvider>(new RelojFijo(Datos.Ahora));
                builder.Services.AddAgendaCasosDeUso();
                builder.Services.AddSingleton<IAgenciaRepositorio>(_agenda);
                builder.Services.AddSingleton<ICitaRepositorio>(_agenda);
                builder.Services.AddSingleton<IEventPublisher>(_agenda);
            },
            app =>
            {
                app.MapAgendaEndpoints();
                app.MapDefaultEndpoints();
            }
        );
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task C1_a_C3_el_recorrido_completo_cumple_el_contrato()
    {
        Como(RolColaborador.Administrador);
        var agencia = await LeerAsync(
            await EnviarAsync(HttpMethod.Put, $"{Agencias}/LOJA", new { nombre = "Matriz Loja", activa = true })
        );
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Agencia, Audiencia, Datos.Agencia));
        var publicados = await LeerAsync(await EnviarAsync(HttpMethod.Post, Horarios, new { horarios = Publicados }));
        Como("ms02-conversacion");
        var agencias = await LeerAsync(await EnviarAsync(HttpMethod.Get, Agencias));
        var libres = await LeerAsync(
            await EnviarAsync(
                HttpMethod.Get,
                $"{Horarios}?desde=2027-01-05T00:00:00-05:00&hasta=2027-01-05T23:59:00-05:00"
            )
        );
        var id = Guid.NewGuid();
        var reservada = await LeerAsync(await ReservarAsync(id, "2027-01-05T15:00:00Z"));
        var reprogramada = await LeerAsync(
            await EnviarAsync(
                HttpMethod.Post,
                $"{Citas}/{id}/reprogramacion",
                new { fechaHora = "2027-01-06T10:00:00-05:00" }
            )
        );
        var confirmada = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Citas}/{id}/confirmacion"));
        var leida = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Citas}/{id}"));

        agencias.EnumerateArray().Single().GetRawText().Should().Be(agencia.GetRawText());
        publicados.GetProperty("horarios").GetArrayLength().Should().Be(2);
        libres.GetProperty("horarios").EnumerateArray().Single().GetDateTimeOffset().Should().Be(Datos.Horario());
        reservada
            .EnumerateObject()
            .Select(p => p.Name)
            .Should()
            .BeEquivalentTo("idCita", "idLead", "agencia", "fechaHora", "estado");
        reservada.GetProperty("estado").GetString().Should().Be("RESERVADA");
        reprogramada.GetProperty("estado").GetString().Should().Be("REPROGRAMADA");
        reprogramada.GetProperty("fechaHora").GetDateTimeOffset().Should().Be(Datos.Horario(6));
        confirmada.GetProperty("estado").GetString().Should().Be("CONFIRMADA");
        leida.GetRawText().Should().Be(confirmada.GetRawText());
        var delLead = await LeerAsync(
            await EnviarAsync(HttpMethod.Get, $"{Citas}?lead={confirmada.GetProperty("idLead").GetString()}")
        );
        delLead.EnumerateArray().Single().GetRawText().Should().Be(confirmada.GetRawText());
    }

    [Theory]
    [InlineData("PUT", Agencias + "/LOJA", RolColaborador.Administrador, "{}")]
    [InlineData("PUT", Agencias + "/LOJA", RolColaborador.Administrador, "{mal")]
    [InlineData("PUT", Agencias + "/loja", RolColaborador.Administrador, """{"nombre":"a","activa":true}""")]
    [InlineData("POST", Horarios, RolColaborador.Agencia, """{"horarios":["2027-01-05T10:00:00"]}""")]
    [InlineData("POST", Horarios, RolColaborador.Agencia, """{"horarios":[1]}""")]
    [InlineData("POST", Horarios, RolColaborador.Agencia, "null")]
    [InlineData("POST", Citas, null, "{}")]
    [InlineData("POST", Citas + "/11111111-1111-1111-1111-111111111111/reprogramacion", null, "{}")]
    public async Task Un_cuerpo_no_valido_es_400_Problema(
        string metodo,
        string ruta,
        RolColaborador? rol,
        string cuerpo
    )
    {
        _api.Autenticar(
            rol is { } r ? TokensPrueba.Para(r, Audiencia) : TokensPrueba.ParaServicio("ms02-conversacion", Audiencia)
        );
        using var peticion = new HttpRequestMessage(new HttpMethod(metodo), ruta)
        {
            Content = new StringContent(cuerpo, Encoding.UTF8, "application/json"),
        };

        var respuesta = await _api.Cliente.SendAsync(peticion, Cancelacion);

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS10.VALIDACION", Cancelacion);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?desde=2027-01-05")]
    [InlineData("?desde=2027-01-06T00:00:00Z&hasta=2027-01-05T00:00:00Z")]
    [InlineData("?desde=2027-01-06T00:00:00Z&hasta=manana")]
    public async Task Consultar_con_un_rango_no_valido_es_400(string consulta)
    {
        Como("ms02-conversacion");

        await (await EnviarAsync(HttpMethod.Get, Horarios + consulta)).DebeSerProblemaAsync(
            HttpStatusCode.BadRequest,
            "MS10.VALIDACION",
            Cancelacion
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("?lead=x")]
    public async Task Listar_sin_lead_es_400(string consulta)
    {
        Como("ms02-conversacion");

        await (await EnviarAsync(HttpMethod.Get, Citas + consulta)).DebeSerProblemaAsync(
            HttpStatusCode.BadRequest,
            "MS10.VALIDACION",
            Cancelacion
        );
    }

    [Fact]
    public async Task Lo_que_no_existe_es_404_y_un_horario_no_disponible_409()
    {
        Como("ms02-conversacion");
        await (await ReservarAsync(Guid.NewGuid(), "2027-01-05T15:00:00Z")).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS10.AGENCIA_NO_ENCONTRADA",
            Cancelacion
        );
        await (await EnviarAsync(HttpMethod.Get, $"{Citas}/{Guid.NewGuid()}")).DebeSerProblemaAsync(
            HttpStatusCode.NotFound,
            "MS10.CITA_NO_ENCONTRADA",
            Cancelacion
        );
        _agenda.Agencias[Datos.Agencia] = new(Datos.Agencia, "Matriz Loja", true);
        await (await ReservarAsync(Guid.NewGuid(), "2027-01-05T15:00:00Z")).DebeSerProblemaAsync(
            HttpStatusCode.Conflict,
            "MS10.HORARIO_NO_PUBLICADO",
            Cancelacion
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("OTRA")]
    public async Task Publicar_en_otra_agencia_o_sin_el_claim_es_403(string? delToken)
    {
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Agencia, Audiencia, delToken));

        var respuesta = await EnviarAsync(HttpMethod.Post, Horarios, new { horarios = Publicados });

        await respuesta.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS10.OTRA_AGENCIA", Cancelacion);
        _agenda.Horarios.Should().BeEmpty();
    }

    [Theory]
    [InlineData("PUT", Agencias + "/LOJA", "ADMINISTRADOR")]
    [InlineData("GET", Agencias, "ADMINISTRADOR AGENCIA ms02-conversacion")]
    [InlineData("POST", Horarios, "AGENCIA")]
    [InlineData("GET", Horarios, "ms02-conversacion")]
    [InlineData("POST", Citas, "ms02-conversacion")]
    [InlineData("GET", Citas, "ms02-conversacion ASESOR AGENCIA")]
    [InlineData("GET", Citas + "/11111111-1111-1111-1111-111111111111", "ms02-conversacion")]
    [InlineData("POST", Citas + "/11111111-1111-1111-1111-111111111111/reprogramacion", "ms02-conversacion")]
    [InlineData("POST", Citas + "/11111111-1111-1111-1111-111111111111/confirmacion", "ms02-conversacion")]
    [InlineData("PUT", Citas + "/11111111-1111-1111-1111-111111111111/recordatorio", "ASESOR")]
    [InlineData("POST", Citas + "/11111111-1111-1111-1111-111111111111/atencion", "AGENCIA")]
    public async Task Sin_token_es_401_y_otro_servicio_o_rol_es_403(string metodo, string ruta, string admitidos)
    {
        var tokens = new Dictionary<string, string>
        {
            ["ADMINISTRADOR"] = TokensPrueba.Para(RolColaborador.Administrador, Audiencia),
            ["AGENCIA"] = TokensPrueba.Para(RolColaborador.Agencia, Audiencia),
            ["ASESOR"] = TokensPrueba.Para(RolColaborador.Asesor, Audiencia),
            ["ms02-conversacion"] = TokensPrueba.ParaServicio("ms02-conversacion", Audiencia),
            ["ms13-notificaciones"] = TokensPrueba.ParaServicio("ms13-notificaciones", Audiencia),
        };
        _api.Autenticar(null);
        (await EnviarAsync(new HttpMethod(metodo), ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _api.Autenticar(TokensPrueba.ParaServicio("ms02-conversacion", "otra"));
        (await EnviarAsync(new HttpMethod(metodo), ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        foreach (var (quien, token) in tokens)
        {
            _api.Autenticar(token);
            var estado = (await EnviarAsync(new HttpMethod(metodo), ruta, metodo == "GET" ? null : new { })).StatusCode;
            if (admitidos.Split(' ').Contains(quien))
            {
                estado.Should().NotBe(HttpStatusCode.Forbidden).And.NotBe(HttpStatusCode.Unauthorized);
            }
            else
            {
                estado.Should().Be(HttpStatusCode.Forbidden, quien);
            }
        }
    }

    [Fact]
    public async Task Paso_25_el_asesor_del_lead_programa_el_recordatorio()
    {
        var (id, lead, asesor) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        _agenda.Citas[id] = Models.Cita.Reservar(id, lead, Datos.Agencia, Datos.Horario(), Datos.Ahora);
        _agenda.Asesores[lead] = Models.AsesorLead.Nuevo(lead, asesor, Datos.Ahora);
        var ruta = $"{Citas}/{id}/recordatorio";

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia));
        var ajeno = await EnviarAsync(HttpMethod.Put, ruta, new { fecha = "2027-01-04T18:00:00Z" });
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var sinZona = await EnviarAsync(HttpMethod.Put, ruta, new { fecha = "2027-01-04T18:00:00" });
        var tarde = await EnviarAsync(HttpMethod.Put, ruta, new { fecha = "2027-01-06T18:00:00Z" });
        var bien = await LeerAsync(await EnviarAsync(HttpMethod.Put, ruta, new { fecha = "2027-01-04T18:00:00Z" }));

        await ajeno.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS10.NO_ES_SU_LEAD", Cancelacion);
        await sinZona.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS10.VALIDACION", Cancelacion);
        await tarde.DebeSerProblemaAsync(HttpStatusCode.Conflict, "MS10.RECORDATORIO_NO_VALIDO", Cancelacion);
        bien.GetProperty("idCita").GetGuid().Should().Be(id);
        _agenda.Citas[id].FechaRecordatorio.Should().Be(new DateTimeOffset(2027, 1, 4, 18, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Pasos_36_a_38_la_agencia_atiende_y_consulta_solo_sus_citas()
    {
        var (id, lead, asesor) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        _agenda.Citas[id] = Models.Cita.Reservar(
            id,
            lead,
            Datos.Agencia,
            Datos.Ahora.AddMinutes(-5),
            Datos.Ahora.AddDays(-1)
        );
        _agenda.Asesores[lead] = Models.AsesorLead.Nuevo(lead, asesor, Datos.Ahora);
        var rango = "desde=2027-01-04T00:00:00Z&hasta=2027-01-05T00:00:00Z";

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Agencia, Audiencia, "OTRA"));
        var ajena = await EnviarAsync(HttpMethod.Post, $"{Citas}/{id}/atencion");
        var agendaAjena = await EnviarAsync(HttpMethod.Get, $"{Citas}?agencia=LOJA&{rango}");
        var porLead = await EnviarAsync(HttpMethod.Get, $"{Citas}?lead={lead}");
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Agencia, Audiencia, Datos.Agencia));
        var atendida = await LeerAsync(await EnviarAsync(HttpMethod.Post, $"{Citas}/{id}/atencion"));
        var agenda = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Citas}?agencia=LOJA&{rango}"));
        var sinRango = await EnviarAsync(HttpMethod.Get, $"{Citas}?agencia=LOJA");
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia));
        var otroAsesor = await EnviarAsync(HttpMethod.Get, $"{Citas}?lead={lead}");
        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var suyas = await LeerAsync(await EnviarAsync(HttpMethod.Get, $"{Citas}?lead={lead}"));

        await ajena.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS10.OTRA_AGENCIA", Cancelacion);
        await agendaAjena.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS10.OTRA_AGENCIA", Cancelacion);
        porLead.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        atendida.GetProperty("estado").GetString().Should().Be("ATENDIDA");
        agenda.GetArrayLength().Should().Be(1);
        await sinRango.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS10.VALIDACION", Cancelacion);
        await otroAsesor.DebeSerProblemaAsync(HttpStatusCode.Forbidden, "MS10.NO_ES_SU_LEAD", Cancelacion);
        suyas.GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task El_asesor_lista_en_un_rango_solo_las_citas_de_sus_leads()
    {
        var asesor = Guid.NewGuid();
        var (suya, ajena) = (Guid.NewGuid(), Guid.NewGuid());
        foreach (var (id, dueno) in new[] { (suya, asesor), (ajena, Guid.NewGuid()) })
        {
            var lead = Guid.NewGuid();
            _agenda.Citas[id] = Models.Cita.Reservar(id, lead, Datos.Agencia, Datos.Horario(), Datos.Ahora);
            _agenda.Asesores[lead] = Models.AsesorLead.Nuevo(lead, dueno, Datos.Ahora);
        }

        _api.Autenticar(TokensPrueba.Para(RolColaborador.Asesor, Audiencia, sujeto: asesor.ToString()));
        var lista = await LeerAsync(
            await EnviarAsync(HttpMethod.Get, $"{Citas}?desde=2027-01-05T00:00:00Z&hasta=2027-01-06T00:00:00Z")
        );
        var fuera = await LeerAsync(
            await EnviarAsync(HttpMethod.Get, $"{Citas}?desde=2027-02-01T00:00:00Z&hasta=2027-02-02T00:00:00Z")
        );
        var incompleto = await EnviarAsync(HttpMethod.Get, $"{Citas}?desde=2027-01-05T00:00:00Z");

        lista.EnumerateArray().Select(c => c.GetProperty("idCita").GetGuid()).Should().Equal(suya);
        fuera.GetArrayLength().Should().Be(0);
        await incompleto.DebeSerProblemaAsync(HttpStatusCode.BadRequest, "MS10.VALIDACION", Cancelacion);
    }

    [Fact]
    public void Los_endpoints_coinciden_con_el_contrato() =>
        _api.Operaciones().Should().BeEquivalentTo(ContratoOpenApi.Operaciones(Audiencia));

    private static async Task<JsonElement> LeerAsync(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>(Cancelacion);
    }

    private void Como(string servicio) => _api.Autenticar(TokensPrueba.ParaServicio(servicio, Audiencia));

    private void Como(RolColaborador rol) => _api.Autenticar(TokensPrueba.Para(rol, Audiencia));

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        _api.EnviarAsync(metodo, ruta, cuerpo, Cancelacion);

    private Task<HttpResponseMessage> ReservarAsync(Guid id, string fechaHora) =>
        EnviarAsync(
            HttpMethod.Post,
            Citas,
            new
            {
                idCita = id,
                idLead = Guid.NewGuid(),
                agencia = Datos.Agencia,
                fechaHora,
            }
        );
}
