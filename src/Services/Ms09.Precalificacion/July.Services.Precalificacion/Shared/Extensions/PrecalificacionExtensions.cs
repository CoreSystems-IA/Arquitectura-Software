using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Precalificaciones.Contracts;
using July.Services.Precalificaciones.Data;
using July.Services.Precalificaciones.Dtos.V1;
using July.Services.Precalificaciones.Features.ConsultarRegla.V1;
using July.Services.Precalificaciones.Features.Precalificar.V1;
using July.Services.Precalificaciones.Features.PublicarRegla.V1;
using July.Services.Precalificaciones.Shared.Clients;
using July.Services.Precalificaciones.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace July.Services.Precalificaciones.Shared.Extensions;

public static class PrecalificacionExtensions
{
    /// <summary>Todo MS-09: casos de uso, Oracle, clientes de MS-04, MS-06 y MS-07, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddPrecalificacion(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddPrecalificacionCasosDeUso();
        builder.Services.AddJulyOracle<PrecalificacionDbContext>(configuracion, NombresRecursos.Esquemas.Ms09);
        builder.Services.AddScoped<IReglaRepositorio, ReglaRepositorio>();
        builder.Services.AddScoped<IEmisiones, EmisionRepositorio>();
        builder.Services.AddHttpClient<ISolicitudes, SolicitudesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms06Solicitud, 5)
        );
        builder.Services.AddHttpClient<ISimulaciones, SimulacionesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms07Simulacion, 5)
        );
        builder.Services.AddHttpClient<IProspectos, ProspectosHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms04Prospectos, 10)
        );
        builder.Services.AddJulyMensajeria<PrecalificacionDbContext>(configuracion);
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddPrecalificacionCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<ICommandHandler<PublicarReglaComando, ReglaDto>, PublicarReglaManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerReglaVigenteConsulta, ReglaDto>, ObtenerReglaVigenteManejador>();
        servicios.AddScoped<ICommandHandler<PrecalificarComando, PrecalificacionDto>, PrecalificarManejador>();
        servicios.AddSingleton<IValidator<PublicarReglaPeticion>, PublicarReglaValidador>();
        servicios.AddSingleton<IValidator<PrecalificarPeticion>, PrecalificarValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapPrecalificacionEndpoints(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        grupo.AddEndpointFilter(
            async (contexto, siguiente) =>
            {
                try
                {
                    return await siguiente(contexto).ConfigureAwait(false);
                }
                catch (DependenciaNoDisponibleException ex)
                {
                    return ResultadosHttp.Problema(ex.Error);
                }
            }
        );
        grupo.MapPublicarRegla().RequireAuthorization(p => p.RequireRole(RolesPanel.ComiteCredito));
        grupo
            .MapConsultarReglaVigente()
            .RequireAuthorization(
                PoliticasJuly.ServiciosORol([NombresRecursos.Servicios.Ms02Conversacion], RolesPanel.ComiteCredito)
            );
        grupo
            .MapPrecalificar()
            .RequireAuthorization(PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion));
        return rutas;
    }

    private static void Configurar(HttpClient cliente, string servicio, int segundos)
    {
        cliente.BaseAddress = new Uri($"https+http://{servicio}");
        cliente.Timeout = TimeSpan.FromSeconds(segundos);
    }
}
