using System.Net;
using System.Net.Sockets;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Oracle.ManagedDataAccess.Client;
using Tests.Shared.Fixtures;

namespace July.BuildingBlocks.IntegrationTests;

/// <summary>Health check «oracle» que registra <c>AddJulyOracle</c>.</summary>
public sealed class SaludTests(OracleFixture oracle)
{
    [Fact]
    public async Task Con_la_base_disponible_esta_sano_y_no_cuenta_para_la_sonda_de_vida()
    {
        var entrada = await ComprobarAsync(oracle.CadenaConexion);

        entrada.Status.Should().Be(HealthStatus.Healthy);
        entrada.Tags.Should().NotContain("vivo");
    }

    [Fact]
    public async Task Con_la_base_caida_no_esta_sano_ni_revela_la_cadena()
    {
        var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        var puerto = ((IPEndPoint)escucha.LocalEndpoint).Port;
        escucha.Stop();
        const string clave = "ClaveQueNoDebeSalir1";
        var cadena = new OracleConnectionStringBuilder(oracle.CadenaConexion)
        {
            DataSource = $"127.0.0.1:{puerto}/FREEPDB1",
            Password = clave,
        }.ConnectionString;

        var entrada = await ComprobarAsync(cadena);

        entrada.Status.Should().Be(HealthStatus.Unhealthy);
        entrada.Description.Should().NotContain(clave).And.NotContain($"{puerto}").And.NotContain(cadena);
        entrada.Exception.Should().BeNull();
    }

    private static async Task<HealthReportEntry> ComprobarAsync(string cadena)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:bloques"] = cadena })
            .Build();
        var servicios = new ServiceCollection().AddLogging();
        servicios.AddJulyOracle<MensajeriaTests.ContextoPrueba>(configuracion, "bloques");
        await using var proveedor = servicios.BuildServiceProvider();

        var informe = await proveedor
            .GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(TestContext.Current.CancellationToken);
        return informe.Entries["oracle"];
    }
}
