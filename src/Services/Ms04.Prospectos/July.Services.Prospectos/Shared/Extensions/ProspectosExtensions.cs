using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Data;
using July.Services.Prospectos.Dtos.V1;
using July.Services.Prospectos.Features.ConsultarSocio.V1;
using July.Services.Prospectos.Features.CrearProspecto.V1;
using July.Services.Prospectos.Features.ObtenerProspecto.V1;
using July.Services.Prospectos.Features.RegistrarConsentimiento.V1;
using July.Services.Prospectos.Features.RegistrarIdentidad.V1;
using July.Services.Prospectos.Shared.Clients;
using July.Services.Prospectos.Shared.Data;
using July.Services.Shared.Recursos;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace July.Services.Prospectos.Shared.Extensions;

public static class ProspectosExtensions
{
    /// <summary>Todo MS-04: casos de uso, Oracle, cifrado, core simulado, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddProspectos(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddProspectosCasosDeUso();
        builder.Services.AddSingleton<IProveedorLlaves>(new ProveedorLlavesConfiguracion(configuracion));
        builder.Services.AddSingleton<CifradorColumna>();
        builder.Services.AddJulyOracle<ProspectosDbContext>(configuracion, NombresRecursos.Esquemas.Ms04);
        builder.Services.AddScoped<IProspectoRepositorio, ProspectoRepositorio>();
        builder.Services.Configure<OpcionesSistemaCore>(configuracion.GetSection(OpcionesSistemaCore.Seccion));
        builder.Services.Configure<DatosSistemaCoreSimulado>(configuracion.GetSection(OpcionesSistemaCore.Seccion));
        builder.Services.AddSingleton<ISistemaCore, SistemaCoreSimulado>();
        builder.Services.AddJulyMensajeria<ProspectosDbContext>(configuracion);
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddProspectosCasosDeUso(this IServiceCollection servicios)
    {
        servicios.AddScoped<ICommandHandler<CrearProspectoComando, ProspectoDto>, CrearProspectoManejador>();
        servicios.AddScoped<
            ICommandHandler<RegistrarConsentimientoComando, ProspectoDto>,
            RegistrarConsentimientoManejador
        >();
        servicios.AddScoped<ICommandHandler<RegistrarIdentidadComando, ProspectoDto>, RegistrarIdentidadManejador>();
        servicios.AddScoped<ICommandHandler<ConsultarSocioComando, SocioDto>, ConsultarSocioManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerProspectoConsulta, ProspectoDto>, ObtenerProspectoManejador>();
        servicios.AddSingleton<IValidator<CrearProspectoComando>, CrearProspectoValidador>();
        servicios.AddSingleton<IValidator<ConsentimientoPeticion>, ConsentimientoValidador>();
        servicios.AddSingleton<IValidator<IdentidadPeticion>, IdentidadValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapProspectosEndpoints(this IEndpointRouteBuilder rutas)
    {
        var conversacion = PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion);
        rutas.MapCrearProspecto().RequireAuthorization(conversacion);
        rutas.MapRegistrarConsentimiento().RequireAuthorization(conversacion);
        rutas.MapRegistrarIdentidad().RequireAuthorization(conversacion);
        rutas.MapConsultarSocio().RequireAuthorization(conversacion);
        rutas
            .MapObtenerProspecto()
            .RequireAuthorization(
                PoliticasJuly.SoloServicios(
                    NombresRecursos.Servicios.Ms02Conversacion,
                    NombresRecursos.Servicios.Ms06Solicitud,
                    NombresRecursos.Servicios.Ms09Precalificacion,
                    NombresRecursos.Servicios.Ms11Entrega
                )
            );
        return rutas;
    }
}
