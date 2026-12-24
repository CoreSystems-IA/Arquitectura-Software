using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Comprension.Shared.Clients;
using July.Services.Shared.Recursos;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace July.Services.Comprension.Shared.Extensions;

public static class ComprensionExtensions
{
    /// <summary>Todo MS-03: el caso de uso, sus clientes, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddComprension(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddComprensionCasosDeUso();
        builder.Services.Configure<OpcionesComprension>(configuracion.GetSection(OpcionesComprension.Seccion));
        builder.Services.AddSingleton<IChatClient, ClienteLlmSimulado>();
        builder.Services.AddHttpClient<ICatalogoLineas, CatalogoLineasHttp>(cliente =>
            cliente.BaseAddress = new Uri($"https+http://{NombresRecursos.Servicios.Ms08Catalogo}")
        );
        builder.Services.AddJulyMensajeriaSinEstado(configuracion);
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejador y validador, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddComprensionCasosDeUso(this IServiceCollection servicios)
    {
        servicios.AddScoped<ICommandHandler<DetectarIntencionComando, IntencionDto>, DetectarIntencionManejador>();
        servicios.AddSingleton<IValidator<DetectarIntencionComando>, DetectarIntencionValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapComprensionEndpoints(this IEndpointRouteBuilder rutas)
    {
        rutas
            .MapDetectarIntencion()
            .RequireAuthorization(PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion));
        return rutas;
    }
}
