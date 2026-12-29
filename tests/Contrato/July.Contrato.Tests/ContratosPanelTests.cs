using System.Net;
using July.Panel.Bff.Clients;
using July.Panel.Bff.Features.Escrituras;
using July.Panel.Bff.Features.Lecturas;
using July.Services.Agenda.Shared.Extensions;
using July.Services.Asignacion.Shared.Extensions;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Shared.Extensions;
using July.Services.Catalogo.Shared.Extensions;
using July.Services.Conversaciones.Shared.Extensions;
using July.Services.Entrega.Shared.Extensions;
using July.Services.Leads.Shared.Extensions;
using July.Services.Notificaciones.Shared.Extensions;
using July.Services.Precalificaciones.Shared.Extensions;
using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using PactNet;
using PactNet.Matchers;
using Tests.Shared.Api;
using Tests.Shared.Contratos;
using Tests.Shared.Seguridad;
using Agenda = July.Services.Agenda;
using Asignacion = July.Services.Asignacion;
using Auditoria = July.Services.Auditoria;
using Catalogo = July.Services.Catalogo;
using Conversacion = July.Services.Conversaciones;
using Entrega = July.Services.Entrega;
using Leads = July.Services.Leads;
using Notificaciones = July.Services.Notificaciones;
using Precalificacion = July.Services.Precalificaciones;
using Solicitudes = July.Services.Solicitudes;

namespace July.Contrato.Tests;

/// <summary>
/// El BFF del panel con cada servicio al que llama: un pacto por proveedor con la lectura de la que usa campos, y la
/// comprobación de que todo destino que puede pedir existe en el contrato de su dueño.
/// </summary>
public sealed class ContratosPanelTests
{
    private const string Panel = "bff-panel";

    private static readonly Guid Sujeto = new("44444444-4444-4444-4444-444444444444");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public void Todo_destino_del_BFF_existe_en_el_contrato_de_su_servicio()
    {
        var destinos = Lecturas
            .Directas.Select(l => (l.Servicio, Operacion: "GET " + l.Destino))
            .Concat(Lecturas.Publicaciones.Values.Select(p => (p.Servicio, "GET " + p.Destino)))
            .Concat(Escrituras.Permitidas.Select(e => (e.Servicio, $"{e.Metodo} /v1{e.Ruta}")))
            .Concat([
                ("ms05-leads", "GET /v1/leads"),
                ("ms05-leads", "GET /v1/leads/{id}"),
                ("ms11-entrega", "GET /v1/fichas/{id}"),
                ("ms12-asignacion", "GET /v1/asignaciones"),
                ("ms10-agenda", "GET /v1/citas"),
                ("ms06-solicitud", "GET /v1/solicitudes/revision"),
                ("ms02-conversacion", "GET /v1/conversaciones/{id}"),
            ]);

        foreach (var (servicio, operacion) in destinos)
        {
            ContratoOpenApi.Operaciones(servicio).Select(SinNombres).Should().Contain(SinNombres(operacion), servicio);
        }
    }

    [Fact]
    public async Task MS05_lista_los_leads()
    {
        var repositorio = new Leads.TestShared.RepositorioEnMemoria(new());
        repositorio.Leads.Add(Leads.TestShared.Datos.Lead());
        await PactarAsync(
            "ms05-leads",
            RolColaborador.JefeComercial,
            "/v1/leads",
            Match.MinType(new { idLead = Match.Type(Guid.Empty) }, 1),
            builder =>
            {
                builder.Services.AddLeadsCasosDeUso();
                builder.Services.AddSingleton<Leads.Contracts.ILeadRepositorio>(repositorio);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(
                    new Leads.TestShared.PublicadorEnMemoria()
                );
                builder.Services.AddSingleton<Leads.Contracts.ICatalogoLineas>(new Leads.TestShared.CatalogoFalso());
            },
            app => app.MapLeadsEndpoints()
        );
    }

    [Fact]
    public async Task MS12_da_las_asignaciones_por_lote()
    {
        var entorno = new Asignacion.TestShared.AsignacionesEnMemoria();
        var asignacion = Asignacion.Models.Asignacion.Nueva(Guid.NewGuid(), DateTimeOffset.UtcNow);
        asignacion.Activar(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "MICRO",
            EstadoLead.Precalificado,
            DateTimeOffset.UtcNow,
            TimeSpan.Zero
        );
        entorno.Filas.Add(asignacion);
        await PactarAsync(
            "ms12-asignacion",
            RolColaborador.JefeComercial,
            $"/v1/asignaciones?lead={asignacion.IdLead}",
            Match.MinType(new { idLead = Match.Type(Guid.Empty) }, 1),
            builder =>
            {
                builder.Services.AddAsignacionCasosDeUso();
                builder.Services.AddSingleton(Asignacion.TestShared.Datos.Cifrador());
                builder.Services.AddSingleton<Asignacion.Contracts.IAsignacionRepositorio>(entorno);
                builder.Services.AddSingleton<Asignacion.Contracts.IColaboradorRepositorio>(entorno);
                builder.Services.AddSingleton<Asignacion.Contracts.IReglaRepositorio>(entorno);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(entorno);
            },
            app => app.MapAsignacionEndpoints()
        );
    }

    [Fact]
    public async Task MS02_da_las_plantillas_vigentes_con_su_tipo()
    {
        var plantillas = new Conversacion.TestShared.PlantillasEnMemoria();
        await PactarAsync(
            "ms02-conversacion",
            RolColaborador.Administrador,
            "/v1/plantillas/vigentes",
            Match.MinType(new { tipo = Match.Type("MENU") }, 1),
            builder => RegistrarConversacion(builder, plantillas),
            app => app.MapConversacionEndpoints()
        );
    }

    [Fact]
    public async Task MS06_da_la_bandeja_de_revision()
    {
        var repositorio = new Solicitudes.TestShared.RepositorioEnMemoria(new());
        var solicitud = await Solicitudes.TestShared.Datos.CompletaAsync();
        solicitud.GetType().GetProperty(nameof(solicitud.Estado))!.SetValue(solicitud, EstadoSolicitud.EnResolucion);
        repositorio.Filas[solicitud.IdSolicitud] = solicitud;
        await PactarAsync(
            "ms06-solicitud",
            RolColaborador.ComiteCredito,
            "/v1/solicitudes/revision",
            Match.MinType(new { idSolicitud = Match.Type(Guid.Empty), idLead = Match.Type(Guid.Empty) }, 1),
            builder =>
            {
                builder.Services.AddSolicitudCasosDeUso();
                builder.Services.AddSingleton<Solicitudes.Contracts.ISolicitudRepositorio>(repositorio);
                builder.Services.AddSingleton<Solicitudes.Contracts.IProspectos>(
                    new Solicitudes.TestShared.ProspectosFalso()
                );
                builder.Services.AddSingleton<Solicitudes.Contracts.ICatalogoLineas>(
                    new Solicitudes.TestShared.CatalogoFalso()
                );
                builder.Services.AddSingleton<Solicitudes.Contracts.ISimulaciones>(
                    new Solicitudes.TestShared.SimulacionesFalso()
                );
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(
                    new Solicitudes.TestShared.PublicadorEnMemoria()
                );
            },
            app => app.MapSolicitudEndpoints()
        );
    }

    [Fact]
    public async Task MS08_da_el_catalogo()
    {
        var repositorio = new Catalogo.TestShared.RepositorioEnMemoria();
        repositorio.Sembrar(Catalogo.TestShared.Datos.Version());
        await PactarAsync(
            "ms08-catalogo",
            RolColaborador.ProductosCredito,
            "/v1/lineas-credito",
            Match.MinType(new { codigo = Match.Type("MICRO") }, 1),
            builder =>
            {
                builder.Services.AddCatalogoCasosDeUso();
                builder.Services.AddSingleton<Catalogo.Contracts.ILineaRepositorio>(repositorio);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(
                    new Catalogo.TestShared.PublicadorEnMemoria()
                );
            },
            app => app.MapCatalogoEndpoints()
        );
    }

    [Fact]
    public async Task MS09_da_la_regla_vigente()
    {
        var reglas = new Precalificacion.TestShared.ReglasEnMemoria();
        var salida = new Precalificacion.TestShared.OutboxEnMemoria();
        var fuentes = new Precalificacion.TestShared.FuentesFalsas();
        reglas.Filas.Add(
            Precalificacion.Models.ReglaNegocio.Publicar(
                Guid.NewGuid(),
                "v1",
                40,
                18,
                70,
                5,
                Sujeto,
                DateTimeOffset.UtcNow
            )
        );
        await PactarAsync(
            "ms09-precalificacion",
            RolColaborador.ComiteCredito,
            "/v1/reglas-precalificacion/vigente",
            new { version = Match.Type("v1") },
            builder =>
            {
                builder.Services.AddPrecalificacionCasosDeUso();
                builder.Services.AddSingleton<Precalificacion.Contracts.IReglaRepositorio>(reglas);
                builder.Services.AddSingleton<Precalificacion.Contracts.IEmisiones>(salida);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(salida);
                builder.Services.AddSingleton<Precalificacion.Contracts.ISolicitudes>(fuentes);
                builder.Services.AddSingleton<Precalificacion.Contracts.ISimulaciones>(fuentes);
                builder.Services.AddSingleton<Precalificacion.Contracts.IProspectos>(fuentes);
            },
            app => app.MapPrecalificacionEndpoints()
        );
    }

    [Fact]
    public async Task MS10_da_las_agencias()
    {
        var agenda = Agenda.TestShared.AgendaEnMemoria.Con();
        await PactarAsync(
            "ms10-agenda",
            RolColaborador.Administrador,
            "/v1/agencias",
            Match.MinType(new { codigo = Match.Type("LOJA") }, 1),
            builder =>
            {
                builder.Services.AddAgendaCasosDeUso();
                builder.Services.AddSingleton<Agenda.Contracts.IAgenciaRepositorio>(agenda);
                builder.Services.AddSingleton<Agenda.Contracts.ICitaRepositorio>(agenda);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(agenda);
            },
            app => app.MapAgendaEndpoints()
        );
    }

    [Fact]
    public async Task MS11_da_la_regla_de_prioridad_vigente()
    {
        var reglas = new Entrega.TestShared.ReglasEnMemoria();
        var fichas = new Entrega.TestShared.FichasEnMemoria();
        reglas.Filas.Add(Entrega.TestShared.Datos.Regla());
        await PactarAsync(
            "ms11-entrega",
            RolColaborador.JefeComercial,
            "/v1/reglas-prioridad/vigente",
            new { version = Match.Type("v1") },
            builder =>
            {
                builder.Services.AddEntregaCasosDeUso();
                builder.Services.AddSingleton<Entrega.Contracts.IReglaRepositorio>(reglas);
                builder.Services.AddSingleton<Entrega.Contracts.IFichaRepositorio>(fichas);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(fichas);
                builder.Services.AddSingleton<Entrega.Contracts.ISincronizacionRepositorio>(
                    new Entrega.TestShared.SincronizacionesEnMemoria(fichas)
                );
            },
            app => app.MapEntregaEndpoints()
        );
    }

    [Fact]
    public async Task MS13_da_los_avisos_propios()
    {
        var avisos = new Notificaciones.TestShared.AvisosEnMemoria();
        avisos.Agregar(
            Notificaciones.Models.Aviso.Crear(
                Guid.NewGuid(),
                null,
                Sujeto,
                null,
                "Tiene un lead nuevo",
                DateTimeOffset.UtcNow
            )
        );
        await PactarAsync(
            "ms13-notificaciones",
            RolColaborador.Asesor,
            "/v1/avisos",
            Match.MinType(new { idAviso = Match.Type(Guid.Empty), contenido = Match.Type("aviso") }, 1),
            builder =>
            {
                builder.Services.AddNotificacionesCasosDeUso();
                builder.Services.AddSingleton<Notificaciones.Contracts.IAvisoRepositorio>(avisos);
                builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(avisos);
            },
            app => app.MapNotificacionesEndpoints()
        );
    }

    [Fact]
    public async Task MS14_da_el_recorrido_de_un_lead()
    {
        var bitacora = new Auditoria.TestShared.BitacoraEnMemoria();
        var lead = Guid.NewGuid();
        bitacora.Anotar([.. Auditoria.TestShared.Datos.Muestras(lead)]);
        await PactarAsync(
            "ms14-auditoria",
            RolColaborador.ProteccionDatos,
            $"/v1/leads/{lead}/recorrido",
            Match.MinType(new { entidad = Match.Type("Lead"), atributo = Match.Type("estado") }, 1),
            builder =>
            {
                builder.Services.AddAuditoriaCasosDeUso();
                builder.Services.AddSingleton<IBitacoraRepositorio>(bitacora);
            },
            app => app.MapAuditoriaEndpoints()
        );
    }

    private static string SinNombres(string operacion) =>
        System.Text.RegularExpressions.Regex.Replace(operacion, @"\{[^}]*\}", "{}");

    private static void RegistrarConversacion(
        WebApplicationBuilder builder,
        Conversacion.TestShared.PlantillasEnMemoria p
    )
    {
        builder.Services.AddConversacionCasosDeUso();
        builder.Services.AddSingleton(Conversacion.TestShared.Datos.Cifrador);
        builder.Services.AddSingleton<Conversacion.Contracts.IConversacionRepositorio>(
            new Conversacion.TestShared.ConversacionesEnMemoria()
        );
        builder.Services.AddSingleton<Conversacion.Contracts.IPlantillaRepositorio>(p);
        builder.Services.AddSingleton<Conversacion.Contracts.IParametroRepositorio>(
            new Conversacion.TestShared.ParametrosEnMemoria()
        );
        builder.Services.AddSingleton<Conversacion.Contracts.IProspectos>(
            new Conversacion.TestShared.ProspectosDoble()
        );
        builder.Services.AddSingleton<BuildingBlocks.Core.Messaging.IEventPublisher>(
            new Conversacion.TestShared.PublicadorEnMemoria()
        );
    }

    /// <summary>El consumidor es el cliente real del BFF; el proveedor, la API con dobles y el rol del colaborador.</summary>
    private static async Task PactarAsync(
        string proveedor,
        RolColaborador rol,
        string ruta,
        object cuerpo,
        Action<WebApplicationBuilder> registrar,
        Action<WebApplication> mapear
    )
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Panel, proveedor, config).WithHttpInteractions();
        var partes = ruta.Split('?');
        var peticion = pacto.UponReceiving("la lectura del panel").WithRequest(HttpMethod.Get, partes[0]);
        foreach (var par in partes.Skip(1).SelectMany(c => c.Split('&')).Select(c => c.Split('=')))
        {
            peticion = peticion.WithQuery(par[0], par[1]);
        }

        peticion.WillRespond().WithStatus(HttpStatusCode.OK).WithJsonBody(cuerpo);
        await pacto.VerifyAsync(async servidor =>
        {
            using var fabrica = new Fabrica(servidor.MockServerUri);
            var r = await new Servicios(fabrica).LeerAsync(proveedor, ruta, "Bearer pacto", Cancelacion);
            r.Ok.Should().BeTrue();
        });

        await ContratosHttpTests.VerificarAsync(
            Pactos.Archivo(config, Panel, proveedor),
            proveedor,
            registrar,
            mapear,
            Panel,
            TokensPrueba.Para(rol, proveedor, sujeto: Sujeto.ToString())
        );
    }

    private sealed class Fabrica(Uri direccion) : IHttpClientFactory, IDisposable
    {
        private readonly HttpClient _http = new() { BaseAddress = direccion };

        public HttpClient CreateClient(string name) => _http;

        public void Dispose() => _http.Dispose();
    }
}
