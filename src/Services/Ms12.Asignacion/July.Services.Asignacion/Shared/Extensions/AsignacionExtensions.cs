using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Asignacion.Contracts;
using July.Services.Asignacion.Data;
using July.Services.Asignacion.Dtos.V1;
using July.Services.Asignacion.Features;
using July.Services.Asignacion.Features.AceptarAsignacion.V1;
using July.Services.Asignacion.Features.ConsultarRegla.V1;
using July.Services.Asignacion.Features.ListarAsignaciones.V1;
using July.Services.Asignacion.Features.ListarColaboradores.V1;
using July.Services.Asignacion.Features.MarcarDisponibilidad.V1;
using July.Services.Asignacion.Features.ProcesarAsignacion.V1;
using July.Services.Asignacion.Features.PublicarRegla.V1;
using July.Services.Asignacion.Features.ReactivarLead.V1;
using July.Services.Asignacion.Features.ReasignarLead.V1;
using July.Services.Asignacion.Features.RecibirEvento.V1;
using July.Services.Asignacion.Features.RegistrarColaborador.V1;
using July.Services.Asignacion.Shared.Clients;
using July.Services.Asignacion.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace July.Services.Asignacion.Shared.Extensions;

public static class AsignacionExtensions
{
    /// <summary>Casos de uso, Oracle, cifrado, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddAsignacion(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddAsignacionCasosDeUso();
        builder.Services.Configure<OpcionesAsignacion>(configuracion.GetSection(OpcionesAsignacion.Seccion));
        builder.Services.AddSingleton<IProveedorLlaves>(new ProveedorLlavesConfiguracion(configuracion));
        builder.Services.AddSingleton<CifradorColumna>();
        builder.Services.AddJulyOracle<AsignacionDbContext>(configuracion, NombresRecursos.Esquemas.Ms12);
        builder.Services.AddScoped<IColaboradorRepositorio, ColaboradorRepositorio>();
        builder.Services.AddScoped<IAsignacionRepositorio, AsignacionRepositorio>();
        builder.Services.AddScoped<IReglaRepositorio, ReglaRepositorio>();
        builder.Services.AddHttpClient<ICriteriosPrioridad, CriteriosPrioridadHttp>(c =>
        {
            c.BaseAddress = new Uri($"https+http://{NombresRecursos.Servicios.Ms11Entrega}");
            c.Timeout = TimeSpan.FromSeconds(5);
        });
        builder.Services.AddJulyMensajeria<AsignacionDbContext>(configuracion);
        builder.Services.AddHostedService<CitaConfirmadaConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<RecordatorioSinRespuestaConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<LeadSincronizadoConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<SincronizacionFallidaConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<CitaReservadaConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<CitaReprogramadaConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<LeadCerradoConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<CitaAtendidaConsumidor<AsignacionDbContext>>();
        builder.Services.AddHostedService<SolicitudResueltaConsumidor<AsignacionDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>El trabajo que asigna y vigila los plazos. El estado vive en Oracle; Quartz solo dispara.</summary>
    public static IHostApplicationBuilder AddAsignacionTrabajos(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddQuartz(q =>
            q.ScheduleJob<AsignacionJob>(t =>
                t.StartNow().WithSimpleSchedule(s => s.WithIntervalInSeconds(5).RepeatForever())
            )
        );
        builder.Services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddAsignacionCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<Asignador>();
        servicios.AddScoped<
            ICommandHandler<RegistrarColaboradorComando, ColaboradorDto>,
            RegistrarColaboradorManejador
        >();
        servicios.AddScoped<
            ICommandHandler<MarcarDisponibilidadComando, ColaboradorDto>,
            MarcarDisponibilidadManejador
        >();
        servicios.AddScoped<
            IQueryHandler<ListarColaboradoresConsulta, IReadOnlyList<ColaboradorDto>>,
            ListarColaboradoresManejador
        >();
        servicios.AddScoped<ICommandHandler<PublicarReglaComando, ReglaDto>, PublicarReglaManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto>, ObtenerReglaVigenteManejador>();
        servicios.AddScoped<ICommandHandler<RecibirEventoComando, bool>, RecibirEventoManejador>();
        servicios.AddScoped<ICommandHandler<ProcesarAsignacionComando, bool>, ProcesarAsignacionManejador>();
        servicios.AddScoped<ICommandHandler<ProcesarPendientesComando, int>, ProcesarPendientesManejador>();
        servicios.AddScoped<ICommandHandler<ReactivarLeadComando, bool>, ReactivarLeadManejador>();
        servicios.AddScoped<ICommandHandler<AceptarAsignacionComando, AsignacionDto>, AceptarAsignacionManejador>();
        servicios.AddScoped<ICommandHandler<ReasignarLeadComando, AsignacionDto>, ReasignarLeadManejador>();
        servicios.AddScoped<
            IQueryHandler<ListarAsignacionesConsulta, IReadOnlyList<AsignacionDto>>,
            ListarAsignacionesManejador
        >();
        servicios.AddSingleton<IValidator<RegistrarColaboradorPeticion>, RegistrarColaboradorValidador>();
        servicios.AddSingleton<IValidator<PublicarReglaPeticion>, PublicarReglaValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapAsignacionEndpoints(this IEndpointRouteBuilder rutas)
    {
        string[] jefeOAdmin = [RolesPanel.JefeComercial, RolesPanel.Administrador];
        rutas.MapRegistrarColaborador().RequireAuthorization(p => p.RequireRole(RolesPanel.Administrador));
        rutas.MapListarColaboradores().RequireAuthorization(p => p.RequireRole(jefeOAdmin));
        rutas.MapMarcarDisponibilidad().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas.MapPublicarRegla().RequireAuthorization(p => p.RequireRole(RolesPanel.JefeComercial));
        rutas.MapConsultarReglaVigente().RequireAuthorization(p => p.RequireRole(jefeOAdmin));
        rutas
            .MapListarAsignaciones()
            .RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor, RolesPanel.JefeComercial));
        rutas.MapAceptarAsignacion().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas.MapReasignarLead().RequireAuthorization(p => p.RequireRole(RolesPanel.JefeComercial));
        return rutas;
    }
}
