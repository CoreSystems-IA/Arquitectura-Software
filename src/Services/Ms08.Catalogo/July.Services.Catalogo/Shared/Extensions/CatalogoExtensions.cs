using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Data;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Catalogo.Features.AplicarTasa.V1;
using July.Services.Catalogo.Features.ConsultarCatalogo.V1;
using July.Services.Catalogo.Features.PublicarLinea.V1;
using July.Services.Catalogo.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace July.Services.Catalogo.Shared.Extensions;

public static class CatalogoExtensions
{
    /// <summary>Todo MS-08: casos de uso, Oracle, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddCatalogo(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddCatalogoCasosDeUso();
        builder.Services.AddJulyOracle<CatalogoDbContext>(configuracion, NombresRecursos.Esquemas.Ms08);
        builder.Services.AddScoped<ILineaRepositorio, LineaRepositorio>();
        builder.Services.AddJulyMensajeria<CatalogoDbContext>(configuracion);
        builder.Services.AddHostedService<ValorPublicadoConsumidor<CatalogoDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddCatalogoCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<
            IQueryHandler<ObtenerLineasVigentesConsulta, IReadOnlyList<LineaDto>>,
            ObtenerLineasVigentesManejador
        >();
        servicios.AddScoped<IQueryHandler<ObtenerLineaConsulta, LineaDto>, ObtenerLineaManejador>();
        servicios.AddScoped<IQueryHandler<ValidarCondicionesConsulta, CondicionesDto>, ValidarCondicionesManejador>();
        servicios.AddScoped<
            IQueryHandler<ConsultarRequisitosConsulta, IReadOnlyList<string>>,
            ConsultarRequisitosManejador
        >();
        servicios.AddScoped<ICommandHandler<PublicarLineaComando, LineaDto>, PublicarLineaManejador>();
        servicios.AddScoped<ICommandHandler<AplicarTasaComando, bool>, AplicarTasaManejador>();
        servicios.AddSingleton<IValidator<PublicarLineaPeticion>, PublicarLineaValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapCatalogoEndpoints(this IEndpointRouteBuilder rutas)
    {
        var lectura = PoliticasJuly.ServiciosORol(
            [
                NombresRecursos.Servicios.Ms02Conversacion,
                NombresRecursos.Servicios.Ms03Comprension,
                NombresRecursos.Servicios.Ms05Leads,
                NombresRecursos.Servicios.Ms06Solicitud,
                NombresRecursos.Servicios.Ms07Simulacion,
            ],
            RolesPanel.ProductosCredito
        );
        rutas.MapConsultarCatalogo().RequireAuthorization(lectura);
        rutas.MapPublicarLinea().RequireAuthorization(p => p.RequireRole(RolesPanel.ProductosCredito));
        return rutas;
    }
}
