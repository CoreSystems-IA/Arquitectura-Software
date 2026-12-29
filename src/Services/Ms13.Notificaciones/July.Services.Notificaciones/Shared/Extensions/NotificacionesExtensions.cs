using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Notificaciones.Contracts;
using July.Services.Notificaciones.Data;
using July.Services.Notificaciones.Dtos.V1;
using July.Services.Notificaciones.Features.ConsultarAvisos.V1;
using July.Services.Notificaciones.Features.EntregarAviso.V1;
using July.Services.Notificaciones.Features.MarcarLeido.V1;
using July.Services.Notificaciones.Features.RecibirAviso.V1;
using July.Services.Notificaciones.Shared.Clients;
using July.Services.Notificaciones.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace July.Services.Notificaciones.Shared.Extensions;

public static class NotificacionesExtensions
{
    /// <summary>Casos de uso, Oracle, el servicio de notificaciones, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddNotificaciones(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddNotificacionesCasosDeUso();
        builder.Services.AddJulyOracle<NotificacionesDbContext>(configuracion, NombresRecursos.Esquemas.Ms13);
        builder.Services.AddScoped<IAvisoRepositorio, AvisoRepositorio>();
        builder.Services.Configure<OpcionesNotificaciones>(configuracion.GetSection(OpcionesNotificaciones.Seccion));
        builder.Services.Configure<OpcionesNotificacionesSimuladas>(
            configuracion.GetSection(OpcionesNotificacionesSimuladas.Seccion)
        );
        builder.Services.AddSingleton<IServicioNotificaciones, NotificacionesSimuladas>();
        builder.Services.AddJulyMensajeria<NotificacionesDbContext>(configuracion);
        builder.Services.AddHostedService<EnviarAvisoConsumidor<NotificacionesDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>El trabajo que entrega los avisos pendientes. El estado vive en Oracle; Quartz solo dispara.</summary>
    public static IHostApplicationBuilder AddNotificacionesTrabajos(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddQuartz(q =>
            q.ScheduleJob<EntregaJob>(t =>
                t.StartNow().WithSimpleSchedule(s => s.WithIntervalInSeconds(5).RepeatForever())
            )
        );
        builder.Services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        return builder;
    }

    /// <summary>Manejadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddNotificacionesCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<ICommandHandler<RecibirAvisoComando, bool>, RecibirAvisoManejador>();
        servicios.AddScoped<ICommandHandler<EntregarAvisoComando, bool>, EntregarAvisoManejador>();
        servicios.AddScoped<ICommandHandler<EntregarPendientesComando, int>, EntregarPendientesManejador>();
        servicios.AddScoped<ICommandHandler<MarcarLeidoComando, AvisoDto>, MarcarLeidoManejador>();
        servicios.AddScoped<IQueryHandler<ListarAvisosConsulta, IReadOnlyList<AvisoDto>>, ListarAvisosManejador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapNotificacionesEndpoints(this IEndpointRouteBuilder rutas)
    {
        var cualquierRol = RolesPanel.Todos.ToArray();
        rutas.MapConsultarAvisos().RequireAuthorization(p => p.RequireRole(cualquierRol));
        rutas.MapMarcarLeido().RequireAuthorization(p => p.RequireRole(cualquierRol));
        return rutas;
    }
}
