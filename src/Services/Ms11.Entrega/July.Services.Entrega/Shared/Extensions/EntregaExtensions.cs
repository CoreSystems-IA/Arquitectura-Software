using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Entrega.Contracts;
using July.Services.Entrega.Data;
using July.Services.Entrega.Dtos.V1;
using July.Services.Entrega.Features.ConsultarEntregas.V1;
using July.Services.Entrega.Features.ConsultarFicha.V1;
using July.Services.Entrega.Features.ConsultarRegla.V1;
using July.Services.Entrega.Features.GenerarFicha.V1;
using July.Services.Entrega.Features.PublicarRegla.V1;
using July.Services.Entrega.Features.RecibirEvento.V1;
using July.Services.Entrega.Features.ReintentarEntrega.V1;
using July.Services.Entrega.Features.SincronizarCrm.V1;
using July.Services.Entrega.Shared.Clients;
using July.Services.Entrega.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace July.Services.Entrega.Shared.Extensions;

public static class EntregaExtensions
{
    /// <summary>Casos de uso, Oracle, cifrado, clientes de MS-04 a MS-07, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddEntrega(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddEntregaCasosDeUso();
        builder.Services.AddSingleton<IProveedorLlaves>(new ProveedorLlavesConfiguracion(configuracion));
        builder.Services.AddSingleton<CifradorColumna>();
        builder.Services.AddJulyOracle<EntregaDbContext>(configuracion, NombresRecursos.Esquemas.Ms11);
        builder.Services.AddScoped<IFichaRepositorio, FichaRepositorio>();
        builder.Services.AddScoped<IReglaRepositorio, ReglaRepositorio>();
        builder.Services.AddScoped<ISincronizacionRepositorio, SincronizacionRepositorio>();
        builder.Services.Configure<OpcionesCrm>(configuracion.GetSection(OpcionesCrm.Seccion));
        builder.Services.Configure<OpcionesCrmSimulado>(configuracion.GetSection(OpcionesCrmSimulado.Seccion));
        builder.Services.AddSingleton<ICrmCooperativa, CrmSimulado>();
        builder.Services.AddHttpClient<IProspectos, ProspectosHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms04Prospectos)
        );
        builder.Services.AddHttpClient<ILeads, LeadsHttp>(c => Configurar(c, NombresRecursos.Servicios.Ms05Leads));
        builder.Services.AddHttpClient<ISolicitudes, SolicitudesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms06Solicitud)
        );
        builder.Services.AddHttpClient<ISimulaciones, SimulacionesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms07Simulacion)
        );
        builder.Services.AddJulyMensajeria<EntregaDbContext>(configuracion);
        builder.Services.AddHostedService<LeadPrecalificadoConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<CitaReservadaConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<CitaReprogramadaConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<AsesorAsignadoConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<CitaConfirmadaConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<ReactivacionesAgotadasConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<ConsentimientoRetiradoConsumidor<EntregaDbContext>>();
        builder.Services.AddHostedService<LeadCerradoConsumidor<EntregaDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>El trabajo que arma las fichas pendientes y las envía al CRM. El estado vive en Oracle; Quartz solo dispara.</summary>
    public static IHostApplicationBuilder AddEntregaTrabajos(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddQuartz(q =>
            q.ScheduleJob<FichaJob>(t =>
                t.StartNow().WithSimpleSchedule(s => s.WithIntervalInSeconds(5).RepeatForever())
            )
        );
        builder.Services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddEntregaCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<ICommandHandler<PublicarReglaComando, ReglaDto>, PublicarReglaManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto>, ObtenerReglaVigenteManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerFichaConsulta, FichaDto>, ObtenerFichaManejador>();
        servicios.AddScoped<ICommandHandler<RecibirEventoComando, bool>, RecibirEventoManejador>();
        servicios.AddScoped<ICommandHandler<GenerarFichaComando, bool>, GenerarFichaManejador>();
        servicios.AddScoped<ICommandHandler<GenerarPendientesComando, int>, GenerarPendientesManejador>();
        servicios.AddScoped<ICommandHandler<SincronizarCrmComando, bool>, SincronizarCrmManejador>();
        servicios.AddScoped<ICommandHandler<ReintentarEntregaComando, EntregaDto>, ReintentarEntregaManejador>();
        servicios.AddScoped<
            IQueryHandler<ListarEntregasConsulta, IReadOnlyList<EntregaDto>>,
            ListarEntregasManejador
        >();
        servicios.AddSingleton<IValidator<PublicarReglaPeticion>, PublicarReglaValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapEntregaEndpoints(this IEndpointRouteBuilder rutas)
    {
        rutas.MapPublicarRegla().RequireAuthorization(p => p.RequireRole(RolesPanel.JefeComercial));
        rutas
            .MapConsultarReglaVigente()
            .RequireAuthorization(
                PoliticasJuly.ServiciosORol(
                    [NombresRecursos.Servicios.Ms12Asignacion],
                    RolesPanel.JefeComercial,
                    RolesPanel.Administrador
                )
            );
        rutas.MapReintentarEntrega().RequireAuthorization(p => p.RequireRole(RolesPanel.JefeComercial));
        rutas.MapConsultarEntregas().RequireAuthorization(p => p.RequireRole(RolesPanel.JefeComercial));
        rutas.MapConsultarFicha().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor, RolesPanel.JefeComercial));
        return rutas;
    }

    private static void Configurar(HttpClient cliente, string servicio)
    {
        cliente.BaseAddress = new Uri($"https+http://{servicio}");
        cliente.Timeout = TimeSpan.FromSeconds(5);
    }
}
