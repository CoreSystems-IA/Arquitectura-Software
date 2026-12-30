using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Leads.Contracts;
using July.Services.Leads.Data;
using July.Services.Leads.Dtos.V1;
using July.Services.Leads.Features.CerrarLead.V1;
using July.Services.Leads.Features.ConsultarLeads.V1;
using July.Services.Leads.Features.ElegirLinea.V1;
using July.Services.Leads.Features.IniciarCaptura.V1;
using July.Services.Leads.Features.PrecalificarLead.V1;
using July.Services.Leads.Features.RegistrarDecision.V1;
using July.Services.Leads.Features.RegistrarLead.V1;
using July.Services.Leads.Shared.Clients;
using July.Services.Leads.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace July.Services.Leads.Shared.Extensions;

public static class LeadsExtensions
{
    /// <summary>Todo MS-05: casos de uso, Oracle, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddLeads(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddLeadsCasosDeUso();
        builder.Services.AddJulyOracle<LeadsDbContext>(configuracion, NombresRecursos.Esquemas.Ms05);
        builder.Services.AddScoped<ILeadRepositorio, LeadRepositorio>();
        builder.Services.AddHttpClient<ICatalogoLineas, CatalogoLineasHttp>(c =>
        {
            c.BaseAddress = new Uri($"https+http://{NombresRecursos.Servicios.Ms08Catalogo}");
            c.Timeout = TimeSpan.FromSeconds(5);
        });
        builder.Services.AddJulyMensajeria<LeadsDbContext>(configuracion);
        builder.Services.AddHostedService<PrecalificacionEmitidaConsumidor<LeadsDbContext>>();
        builder.Services.AddHostedService<PrioridadCalculadaConsumidor<LeadsDbContext>>();
        builder.Services.AddHostedService<AsesorAsignadoConsumidor<LeadsDbContext>>();
        builder.Services.AddHostedService<AsignacionAceptadaConsumidor<LeadsDbContext>>();
        builder.Services.AddHostedService<ReactivacionSolicitadaConsumidor<LeadsDbContext>>();
        builder.Services.AddHostedService<LeadSincronizadoConsumidor<LeadsDbContext>>();
        builder.Services.AddHostedService<SolicitudResueltaConsumidor<LeadsDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddLeadsCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<ICommandHandler<RegistrarLeadComando, LeadDto>, RegistrarLeadManejador>();
        servicios.AddScoped<ICommandHandler<CerrarLeadComando, LeadDetalleDto>, CerrarLeadManejador>();
        servicios.AddScoped<ICommandHandler<PrecalificarLeadComando, bool>, PrecalificarLeadManejador>();
        servicios.AddScoped<ICommandHandler<IniciarCapturaComando, LeadDto>, IniciarCapturaManejador>();
        servicios.AddScoped<ICommandHandler<ElegirLineaComando, LeadDto>, ElegirLineaManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarPrioridadComando, bool>, RegistrarPrioridadManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarAsesorComando, bool>, RegistrarAsesorManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarAceptacionComando, bool>, RegistrarAceptacionManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarReactivacionComando, bool>, RegistrarReactivacionManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarCrmComando, bool>, RegistrarCrmManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarResolucionComando, bool>, RegistrarResolucionManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerLeadConsulta, LeadDetalleDto>, ObtenerLeadManejador>();
        servicios.AddScoped<IQueryHandler<ListarLeadsConsulta, IReadOnlyList<LeadDetalleDto>>, ListarLeadsManejador>();
        servicios.AddSingleton<IValidator<ElegirLineaPeticion>, ElegirLineaValidador>();
        servicios.AddSingleton<IValidator<CerrarLeadPeticion>, CerrarLeadValidador>();
        servicios.AddSingleton<IValidator<RegistrarLeadComando>, RegistrarLeadValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapLeadsEndpoints(this IEndpointRouteBuilder rutas)
    {
        var conversacion = PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion);
        rutas.MapRegistrarLead().RequireAuthorization(conversacion);
        rutas.MapIniciarCaptura().RequireAuthorization(conversacion);
        rutas.MapElegirLinea().RequireAuthorization(conversacion);
        rutas.MapCerrarLead().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        rutas
            .MapObtenerLead()
            .RequireAuthorization(
                PoliticasJuly.ServiciosORol(
                    [
                        NombresRecursos.Servicios.Ms02Conversacion,
                        NombresRecursos.Servicios.Ms11Entrega,
                        NombresRecursos.Servicios.Ms12Asignacion,
                        NombresRecursos.Servicios.BffPanel,
                    ],
                    RolesPanel.Asesor,
                    RolesPanel.JefeComercial
                )
            );
        rutas.MapListarLeads().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor, RolesPanel.JefeComercial));
        return rutas;
    }
}
