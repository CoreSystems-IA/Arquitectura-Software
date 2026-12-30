using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Data;
using July.Services.Conversaciones.Dtos.V1;
using July.Services.Conversaciones.Features;
using July.Services.Conversaciones.Features.AceptarDerivacion.V1;
using July.Services.Conversaciones.Features.AprobarCambio.V1;
using July.Services.Conversaciones.Features.AtenderMensaje.V1;
using July.Services.Conversaciones.Features.CerrarConversacion.V1;
using July.Services.Conversaciones.Features.CompletarRetiro.V1;
using July.Services.Conversaciones.Features.ConsultarParametro.V1;
using July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;
using July.Services.Conversaciones.Features.EnviarPlantillaCita.V1;
using July.Services.Conversaciones.Features.ListarConversaciones.V1;
using July.Services.Conversaciones.Features.ObtenerConversacion.V1;
using July.Services.Conversaciones.Features.ObtenerPlantillasVigentes.V1;
using July.Services.Conversaciones.Features.ProponerCambio.V1;
using July.Services.Conversaciones.Features.PublicarPlantilla.V1;
using July.Services.Conversaciones.Features.RechazarCambio.V1;
using July.Services.Conversaciones.Features.TraspasarLead.V1;
using July.Services.Conversaciones.Features.VencerPlazo.V1;
using July.Services.Conversaciones.Shared.Clients;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace July.Services.Conversaciones.Shared.Extensions;

public static class ConversacionExtensions
{
    /// <summary>Todo MS-02: casos de uso, Oracle, clientes HTTP, cifrado, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddConversacion(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddConversacionCasosDeUso();
        builder.Services.AddSingleton<IProveedorLlaves>(new ProveedorLlavesConfiguracion(configuracion));
        builder.Services.AddSingleton<CifradorColumna>();
        builder.Services.AddJulyOracle<ConversacionDbContext>(configuracion, NombresRecursos.Esquemas.Ms02);
        builder.Services.AddScoped<IConversacionRepositorio, ConversacionRepositorio>();
        builder.Services.AddScoped<IPlantillaRepositorio, PlantillaRepositorio>();
        builder.Services.AddScoped<IParametroRepositorio, ParametroRepositorio>();

        // Los POST son repetibles (idempotentes en el destino): vale la resiliencia de ServiceDefaults.
        builder.Services.AddHttpClient<IProspectos, ProspectosHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms04Prospectos, 10)
        );
        builder.Services.AddHttpClient<ILeads, LeadsHttp>(c => Configurar(c, NombresRecursos.Servicios.Ms05Leads, 10));
        builder.Services.AddHttpClient<ISolicitudes, SolicitudesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms06Solicitud, 10)
        );
        builder.Services.AddHttpClient<IComprension, ComprensionHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms03Comprension, 15)
        );
        builder.Services.AddHttpClient<ICatalogoLineas, CatalogoLineasHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms08Catalogo, 5)
        );

        builder.Services.AddHttpClient<ISimulaciones, SimulacionesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms07Simulacion, 10)
        );
        builder.Services.AddHttpClient<IPrecalificaciones, PrecalificacionesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms09Precalificacion, 15)
        );
        builder.Services.AddHttpClient<IAgenda, AgendaHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms10Agenda, 10)
        );

        builder.Services.AddJulyMensajeria<ConversacionDbContext>(configuracion);
        builder.Services.AddHostedService<MensajeRecibidoConsumidor<ConversacionDbContext>>();
        builder.Services.AddHostedService<AsignacionAceptadaConsumidor<ConversacionDbContext>>();
        builder.Services.AddHostedService<LeadCerradoConsumidor<ConversacionDbContext>>();
        builder.Services.AddHostedService<RecordatorioVencidoConsumidor<ConversacionDbContext>>();
        builder.Services.AddHostedService<ReactivacionSolicitadaConsumidor<ConversacionDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>
    /// Los temporizadores: el abandono (A5) y los retiros pendientes (R2). Van aparte para que solo corran donde se
    /// pide (el host de MS-02) y no en las pruebas que componen el servicio.
    /// </summary>
    public static IHostApplicationBuilder AddConversacionTemporizadores(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var tiempo = builder.Configuration.GetValue<TimeSpan?>("Conversacion:TiempoAbandono")
            ?? TimeSpan.FromMinutes(15);

        // «15» se leería como 15 días: el tope lo detiene.
        if (tiempo <= TimeSpan.Zero || tiempo > TimeSpan.FromDays(1))
        {
            throw new InvalidOperationException("Conversacion:TiempoAbandono debe estar entre 00:00:01 y 1.00:00:00.");
        }

        builder.Services.AddSingleton(new OpcionesAbandono(tiempo));
        builder.Services.AddScoped<ICommandHandler<VencerPlazoComando, int>, VencerPlazoManejador>();
        builder.Services.AddQuartz(q =>
        {
            q.ScheduleJob<AbandonoJob>(t =>
                t.StartNow().WithSimpleSchedule(s => s.WithIntervalInMinutes(1).RepeatForever())
            );
            q.ScheduleJob<RetirosPendientesJob>(t =>
                t.StartNow().WithSimpleSchedule(s => s.WithIntervalInMinutes(1).RepeatForever())
            );
        });
        builder.Services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddConversacionCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<Salida>();
        servicios.AddScoped<FlujoDos>();
        servicios.AddScoped<FlujoDosSimulacion>();
        servicios.AddScoped<FlujoDosCierre>();
        servicios.AddScoped<ICommandHandler<AtenderMensajeComando, bool>, AtenderMensajeManejador>();
        servicios.AddScoped<ICommandHandler<AvisarFalloComando, bool>, AvisarFalloManejador>();
        servicios.AddScoped<AtenderMensajeManejador>(); // Retirar, para completar un retiro pendiente.
        servicios.AddScoped<ICommandHandler<CompletarRetiroComando, bool>, CompletarRetiroManejador>();
        servicios.AddScoped<ICommandHandler<CompletarRetirosComando, int>, CompletarRetirosManejador>();
        servicios.AddScoped<ICommandHandler<AbandonarConversacionComando, bool>, AbandonarConversacionManejador>();
        servicios.AddScoped<ICommandHandler<TraspasarLeadComando, bool>, TraspasarLeadManejador>();
        servicios.AddScoped<ICommandHandler<CerrarConversacionComando, bool>, CerrarConversacionManejador>();
        servicios.AddScoped<ICommandHandler<EnviarPlantillaCitaComando, bool>, EnviarPlantillaCitaManejador>();
        servicios.AddScoped<ICommandHandler<AceptarDerivacionComando, ConversacionDto>, AceptarDerivacionManejador>();
        servicios.AddScoped<ICommandHandler<EnviarMensajeAsesorComando, MensajeDto>, EnviarMensajeAsesorManejador>();
        servicios.AddScoped<
            IQueryHandler<ObtenerConversacionConsulta, ConversacionDto>,
            ObtenerConversacionManejador
        >();
        servicios.AddScoped<
            IQueryHandler<ListarConversacionesConsulta, IReadOnlyList<ConversacionResumenDto>>,
            ListarConversacionesManejador
        >();
        servicios.AddScoped<ICommandHandler<PublicarPlantillaComando, PlantillaDto>, PublicarPlantillaManejador>();
        servicios.AddScoped<
            IQueryHandler<ObtenerPlantillasVigentesConsulta, IReadOnlyList<PlantillaDto>>,
            ObtenerPlantillasVigentesManejador
        >();
        servicios.AddScoped<
            IQueryHandler<ConsultarParametroConsulta, ParametroConsultaDto>,
            ConsultarParametroManejador
        >();
        servicios.AddScoped<ICommandHandler<ProponerCambioComando, ParametroDto>, ProponerCambioManejador>();
        servicios.AddScoped<ICommandHandler<AprobarCambioComando, ParametroDto>, AprobarCambioManejador>();
        servicios.AddScoped<ICommandHandler<RechazarCambioComando, ParametroDto>, RechazarCambioManejador>();
        servicios.AddSingleton<IValidator<ProponerCambioPeticion>, ProponerCambioValidador>();
        servicios.AddSingleton<IValidator<MensajeAsesorPeticion>, MensajeAsesorValidador>();
        servicios.AddSingleton<IValidator<PublicarPlantillaPeticion>, PublicarPlantillaValidador>();
        return servicios;
    }

    /// <summary>API del panel: los roles salen del JWT interno.</summary>
    public static IEndpointRouteBuilder MapConversacionEndpoints(this IEndpointRouteBuilder rutas)
    {
        rutas.MapPublicarPlantilla().RequireAuthorization(p => p.RequireRole(RolesPanel.Administrador));
        rutas.MapObtenerPlantillasVigentes().RequireAuthorization(p => p.RequireRole(RolesPanel.Administrador));
        rutas.MapObtenerConversacion().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas.MapListarConversaciones().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas.MapAceptarDerivacion().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas.MapEnviarMensajeAsesor().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas
            .MapConsultarParametro()
            .RequireAuthorization(p => p.RequireRole(RolesPanel.Administrador, RolesPanel.ProductosCredito));
        rutas.MapProponerCambio().RequireAuthorization(p => p.RequireRole(RolesPanel.Administrador));
        rutas.MapAprobarCambio().RequireAuthorization(p => p.RequireRole(RolesPanel.ProductosCredito));
        rutas.MapRechazarCambio().RequireAuthorization(p => p.RequireRole(RolesPanel.ProductosCredito));
        return rutas;
    }

    private static void Configurar(HttpClient cliente, string servicio, int segundos)
    {
        cliente.BaseAddress = new Uri($"https+http://{servicio}");
        cliente.Timeout = TimeSpan.FromSeconds(segundos);
    }
}
