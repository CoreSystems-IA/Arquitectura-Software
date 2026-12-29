using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Shared.Recursos;
using July.Services.Simulaciones.Contracts;
using July.Services.Simulaciones.Data;
using July.Services.Simulaciones.Dtos.V1;
using July.Services.Simulaciones.Features.CalcularSimulacion.V1;
using July.Services.Simulaciones.Features.ConsultarSimulacion.V1;
using July.Services.Simulaciones.Features.SugerirAlternativa.V1;
using July.Services.Simulaciones.Shared.Clients;
using July.Services.Simulaciones.Shared.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace July.Services.Simulaciones.Shared.Extensions;

public static class SimulacionExtensions
{
    /// <summary>Todo MS-07: casos de uso, Oracle, cliente de MS-08, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddSimulacion(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddSimulacionCasosDeUso();
        builder.Services.AddJulyOracle<SimulacionDbContext>(configuracion, NombresRecursos.Esquemas.Ms07);
        builder.Services.AddScoped<ISimulacionRepositorio, SimulacionRepositorio>();
        builder.Services.AddHttpClient<ICatalogoLineas, CatalogoLineasHttp>(c =>
        {
            c.BaseAddress = new Uri($"https+http://{NombresRecursos.Servicios.Ms08Catalogo}");
            c.Timeout = TimeSpan.FromSeconds(5);
        });
        builder.Services.AddJulyMensajeria<SimulacionDbContext>(configuracion);
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddSimulacionCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<ICommandHandler<CalcularSimulacionComando, SimulacionDto>, CalcularSimulacionManejador>();
        servicios.AddScoped<ICommandHandler<SugerirAlternativaComando, AlternativaDto>, SugerirAlternativaManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerSimulacionConsulta, SimulacionDto>, ObtenerSimulacionManejador>();
        servicios.AddScoped<IQueryHandler<GenerarTablaConsulta, IReadOnlyList<CuotaDto>>, GenerarTablaManejador>();
        servicios.AddScoped<
            IQueryHandler<ListarSimulacionesConsulta, IReadOnlyList<SimulacionDto>>,
            ListarSimulacionesManejador
        >();
        servicios.AddSingleton<IValidator<CalcularSimulacionComando>, CalcularSimulacionValidador>();
        servicios.AddSingleton<IValidator<SugerirAlternativaPeticion>, SugerirAlternativaValidador>();
        return servicios;
    }

    /// <summary>Escribe solo MS-02; una simulación la leen también MS-06 y MS-09.</summary>
    public static IEndpointRouteBuilder MapSimulacionEndpoints(this IEndpointRouteBuilder rutas)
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
        var conversacion = PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion);
        grupo.MapCalcularSimulacion().RequireAuthorization(conversacion);
        grupo.MapSugerirAlternativa().RequireAuthorization(conversacion);
        grupo.MapCompararSimulaciones().RequireAuthorization(conversacion);
        grupo
            .MapObtenerSimulacion()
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
