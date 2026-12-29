using July.BuildingBlocks.Messaging.RabbitMQ;
using July.Panel.Bff.Clients;
using July.Panel.Bff.Features.Escrituras;
using July.Panel.Bff.Features.Lecturas;
using July.Panel.Bff.Features.TiempoReal;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.Extensions.Http.Resilience;

namespace July.Panel.Bff.Shared;

public static class PanelExtensions
{
    public const string RutaTiempoReal = "/v1/panel/tiempo-real";

    /// <summary>Lecturas, escrituras y el canal en tiempo real. Sin el JWT interno ni el broker.</summary>
    public static IHostApplicationBuilder AddPanel(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var servicios = builder.Services;
        foreach (var servicio in Servicios.Todos)
        {
            servicios.AddHttpClient(servicio, cliente =>
            {
                cliente.BaseAddress = new Uri($"https+http://{servicio}");
                cliente.Timeout = TimeSpan.FromSeconds(5);
            });
        }

        // Una escritura no se reintenta: podría repetirse el efecto.
        servicios.ConfigureAll<HttpStandardResilienceOptions>(o => o.Retry.DisableForUnsafeHttpMethods());
        servicios.AddSingleton<Servicios>();
        servicios.AddSingleton<Reparto>();
        servicios.AddSignalR();

        // El navegador no puede poner cabeceras en un WebSocket: el token llega en la consulta, solo aquí.
        servicios.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, jwt =>
        {
            jwt.Events ??= new JwtBearerEvents();
            jwt.Events.OnMessageReceived = contexto =>
            {
                if (
                    contexto.Request.Path.StartsWithSegments(RutaTiempoReal)
                    && contexto.Request.Query.TryGetValue("access_token", out var token)
                )
                {
                    contexto.Token = token;
                }

                return Task.CompletedTask;
            };
        });

        // Ese registro escribe la URL con su consulta, y por tanto el token.
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        return builder;
    }

    /// <summary>La suscripción al broker que alimenta el canal en tiempo real.</summary>
    public static IHostApplicationBuilder AddPanelEventos(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.Configure<OpcionesRabbitMq>(builder.Configuration.GetSection(OpcionesRabbitMq.Seccion));
        builder.Services.AddSingleton<ConexionRabbitMq>();
        builder.Services.AddHostedService<EventosPanelConsumidor>();
        return builder;
    }

    public static IEndpointRouteBuilder MapPanelEndpoints(this IEndpointRouteBuilder rutas)
    {
        rutas.MapLecturas();
        rutas.MapEscrituras();
        rutas
            .MapHub<PanelHub>(RutaTiempoReal, o =>
            {
                o.Transports = HttpTransportType.WebSockets;
                o.CloseOnAuthenticationExpiration = true;
            })
            .RequireAuthorization(p => p.RequireRole([.. RolesPanel.Todos]));
        return rutas;
    }
}
