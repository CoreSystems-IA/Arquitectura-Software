using System.Text;
using System.Text.Json;
using July.BuildingBlocks.Core.Cqrs;
using July.Services.Comprension.Features.DetectarIntencion.V1;
using July.Services.Comprension.Shared.Extensions;
using July.Services.Shared.Comprension;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Tests.Shared.Contratos;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(RabbitMqFixture))]

namespace July.Services.Comprension.IntegrationTests;

/// <summary>El servicio compuesto como en producción: RabbitMQ real y un MS-08 de mentira por HTTP.</summary>
public sealed class ComprensionIntegracionTests(RabbitMqFixture rabbitmq)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lee_el_catalogo_por_descubrimiento_de_servicios_y_publica_IntencionDetectada()
    {
        await using var ms08 = await Ms08Async();
        var fabrica = new ConnectionFactory { Uri = new Uri(rabbitmq.CadenaConexion) };
        await using var conexion = await fabrica.CreateConnectionAsync(Cancelacion);
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: Cancelacion);
        await canal.ExchangeDeclareAsync(
            "july.eventos",
            ExchangeType.Topic,
            durable: true,
            cancellationToken: Cancelacion
        );
        var cola = (await canal.QueueDeclareAsync(cancellationToken: Cancelacion)).QueueName;
        await canal.QueueBindAsync(cola, "july.eventos", IntencionDetectada.Clave, cancellationToken: Cancelacion);

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:rabbitmq"] = rabbitmq.CadenaConexion,
                ["services:ms08-catalogo:http:0"] = ms08.Urls.First(),
                ["RabbitMq:Servicio"] = "ms03-comprension",
                ["JwtInterno:Audiencia"] = "ms03-comprension",
                ["JwtInterno:Autoridad"] = "https://identity.july.prueba",
            }
        );
        builder.AddServiceDefaults();
        builder.AddComprension();
        using var host = builder.Build();
        await using var alcance = host.Services.CreateAsyncScope();
        var manejador = alcance.ServiceProvider.GetRequiredService<
            ICommandHandler<DetectarIntencionComando, IntencionDto>
        >();
        var conversacion = Guid.NewGuid();

        var resultado = await manejador.HandleAsync(new(conversacion, "Necesito 5000 para mi tienda"), Cancelacion);

        resultado.Valor.LineaCodigo.Should().Be("MICRO");
        var mensaje = await canal.BasicGetAsync(cola, autoAck: true, Cancelacion);
        mensaje.Should().NotBeNull();
        mensaje!.BasicProperties.AppId.Should().Be("ms03-comprension");
        var json = JsonSerializer.Deserialize<JsonElement>(Encoding.UTF8.GetString(mensaje.Body.Span));
        json.GetProperty("idConversacion").GetGuid().Should().Be(conversacion);
        json.GetProperty("intencion").GetString().Should().Be("CREDITO");
        json.GetProperty("lineaCodigo").GetString().Should().Be("MICRO");
        json.TryGetProperty("monto", out _).Should().BeFalse();
        json.TryGetProperty("destino", out _).Should().BeFalse();
        json.TryGetProperty("texto", out _).Should().BeFalse();
    }

    [Fact]
    public void El_contrato_del_evento_usa_la_clave_de_enrutamiento() =>
        File.ReadAllText(Path.Combine(ContratoOpenApi.Raiz(), "src/Contracts/asyncapi/ms03-comprension/asyncapi.yaml"))
            .Should()
            .Contain($"address: {IntencionDetectada.Clave}");

    private static async Task<WebApplication> Ms08Async()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.MapGet("/v1/lineas-credito", () =>
            Results.Json(new[] { new LineaCatalogo("MICRO", "Microcrédito", ["tienda"]) })
        );
        await app.StartAsync(Cancelacion);
        return app;
    }
}
