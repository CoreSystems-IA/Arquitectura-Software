using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Cifrado;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Canales.Contracts;
using July.Services.Canales.Data;
using July.Services.Canales.Dtos.V1;
using July.Services.Canales.Features;
using July.Services.Canales.Features.AbrirSesion.V1;
using July.Services.Canales.Features.EntregarWeb.V1;
using July.Services.Canales.Features.EnviarMensaje.V1;
using July.Services.Canales.Features.PublicarEntrantes.V1;
using July.Services.Canales.Features.RecibirMensajeWeb.V1;
using July.Services.Canales.Features.RecibirMensajeWhatsapp.V1;
using July.Services.Canales.Shared.Clients;
using July.Services.Canales.Shared.Data;
using July.Services.Shared.Recursos;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;

namespace July.Services.Canales.Shared.Extensions;

public static class CanalesExtensions
{
    /// <summary>Todo MS-01: casos de uso, Redis, Oracle, cifrado, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddCanales(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddCanalesCasosDeUso();
        builder
            .Services.AddOptions<OpcionesCanales>()
            .Bind(configuracion.GetSection(OpcionesCanales.Seccion))
            .Validate(
                o =>
                    o.CapacidadPorMinuto > 0
                    && o.TamanoLote > 0
                    && o.IntervaloPublicacion > TimeSpan.Zero
                    && o.InactividadReclamo > TimeSpan.Zero
                    && o.VentanaWebhook > TimeSpan.Zero,
                "Canales: la capacidad, el lote, el intervalo, la inactividad y la ventana deben ser positivos."
            )
            .ValidateOnStart();
        builder.Services.AddSingleton<IProveedorLlaves>(new ProveedorLlavesConfiguracion(configuracion));
        builder.Services.AddSingleton<CifradorColumna>();
        builder.Services.AddJulyOracle<CanalesDbContext>(configuracion, NombresRecursos.Esquemas.Ms01);
        builder.Services.AddCanalesRedis(
            configuracion.GetConnectionString(NombresRecursos.Redis)
                ?? throw new InvalidOperationException($"Falta ConnectionStrings:{NombresRecursos.Redis}.")
        );
        builder.Services.AddScoped<ICampanas, CampanasRepositorio>();
        builder.Services.AddScoped<IRegistroEntrantes, RegistroEntrantes>();
        builder.Services.AddSingleton<ICanalWhatsapp, CanalWhatsappSimulado>();
        builder.Services.AddSingleton<IVerificadorFirmaWhatsapp, VerificadorFirmaWhatsapp>();
        builder.Services.AddJulyMensajeria<CanalesDbContext>(configuracion);
        builder.Services.AddHostedService<EnviarMensajeConsumidor<CanalesDbContext>>();
        builder.Services.AddHostedService<PublicadorEntrantesTrabajador>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Los puertos de Redis. Se conecta al primer uso y reintenta: el host arranca sin Redis.</summary>
    public static IServiceCollection AddCanalesRedis(this IServiceCollection servicios, string cadena)
    {
        servicios.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var opciones = ConfigurationOptions.Parse(cadena);
            opciones.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(opciones);
        });
        servicios.AddSingleton<IColaEntrada, ColaEntradaRedis>();
        servicios.AddSingleton<ISesionesWeb, SesionesWebRedis>();
        servicios.AddSingleton<ISalidaWeb, SalidaWebRedis>();
        servicios.AddSingleton<IAvisosEspera, AvisosEsperaRedis>();
        return servicios;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddCanalesCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddSingleton<CupoPorMinuto>();
        servicios.AddScoped<AvisoEspera>();
        servicios.AddScoped<ICommandHandler<AbrirSesionComando, SesionDto>, AbrirSesionManejador>();
        servicios.AddScoped<ICommandHandler<RecibirMensajeWebComando, bool>, RecibirMensajeWebManejador>();
        servicios.AddScoped<ICommandHandler<RecibirMensajeWhatsappComando, int>, RecibirMensajeWhatsappManejador>();
        servicios.AddScoped<ICommandHandler<PublicarEntrantesComando, int>, PublicarEntrantesManejador>();
        servicios.AddScoped<ICommandHandler<EnviarMensajeComando, bool>, EnviarMensajeManejador>();
        servicios.AddSingleton<IValidator<AbrirSesionComando>, AbrirSesionValidador>();
        servicios.AddSingleton<IValidator<CuerpoMensajeWeb>, CuerpoMensajeWebValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapCanalesEndpoints(this IEndpointRouteBuilder rutas)
    {
        // El azp del gateway aún no está definido: basta un JWT interno válido.
        rutas.MapAbrirSesion().RequireAuthorization();
        rutas.MapRecibirMensajeWeb().RequireAuthorization();
        rutas.MapRecibirMensajeWhatsapp().RequireAuthorization();
        rutas.MapEntregarWeb().RequireAuthorization();
        return rutas;
    }
}
