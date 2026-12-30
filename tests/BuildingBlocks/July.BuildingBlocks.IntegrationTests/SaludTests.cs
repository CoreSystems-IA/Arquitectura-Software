using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using July.BuildingBlocks.Persistence.Oracle;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Oracle.ManagedDataAccess.Client;
using Tests.Shared.Fixtures;

namespace July.BuildingBlocks.IntegrationTests;

/// <summary>Health check «oracle» de <c>AddJulyOracle</c> y espera de <c>MigrarAsync</c> a la base.</summary>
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
        var puerto = PuertoCerrado();
        const string clave = "ClaveQueNoDebeSalir1";
        var cadena = new OracleConnectionStringBuilder(Desviar(oracle.CadenaConexion, puerto))
        {
            Password = clave,
        }.ConnectionString;

        var entrada = await ComprobarAsync(cadena);

        entrada.Status.Should().Be(HealthStatus.Unhealthy);
        entrada.Description.Should().NotContain(clave).And.NotContain($"{puerto}").And.NotContain(cadena);
        entrada.Exception.Should().BeNull();
    }

    [Fact]
    public async Task Migrar_con_la_base_caida_sigue_esperando()
    {
        await using var proveedor = Proveedor(Desviar(oracle.CadenaConexion, PuertoCerrado()));
        using var fin = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        fin.CancelAfter(TimeSpan.FromSeconds(5));

        var migrar = () => proveedor.MigrarAsync<MensajeriaTests.ContextoPrueba>(fin.Token);

        await migrar.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Migrar_termina_cuando_la_base_aparece()
    {
        var cancelacion = TestContext.Current.CancellationToken;
        var cadena = await oracle.CrearEsquemaAsync("bloques_tarde");
        var real = Regex.Match(cadena, @"HOST=([^)]+)\)\(PORT=(\d+)").Groups;
        var puerto = PuertoCerrado();
        await using var proveedor = Proveedor(Desviar(cadena, puerto), "bloques_tarde");

        var migrar = proveedor.MigrarAsync<MensajeriaTests.ContextoPrueba>(cancelacion);
        await Task.Delay(TimeSpan.FromSeconds(3), cancelacion);
        migrar.IsCompleted.Should().BeFalse();
        using var fin = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        using var reenvio = new TcpListener(IPAddress.Loopback, puerto);
        reenvio.Start();
        var tarea = MensajeriaTests.ReenviarAsync(reenvio, new Uri($"tcp://{real[1]}:{real[2]}"), fin.Token);
        await migrar;

        OracleConnection.ClearAllPools(); // Sin esto el reenvío espera a las conexiones que quedan en el pool.
        await fin.CancelAsync();
        await tarea;
    }

    private static int PuertoCerrado()
    {
        using var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        return ((IPEndPoint)escucha.LocalEndpoint).Port;
    }

    private static string Desviar(string cadena, int puerto) =>
        new OracleConnectionStringBuilder(cadena) { DataSource = $"127.0.0.1:{puerto}/FREEPDB1" }.ConnectionString;

    private static ServiceProvider Proveedor(string cadena, string esquema = "bloques")
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [$"ConnectionStrings:{esquema}"] = cadena })
            .Build();
        var servicios = new ServiceCollection().AddLogging();
        servicios.AddJulyOracle<MensajeriaTests.ContextoPrueba>(configuracion, esquema);
        return servicios.BuildServiceProvider();
    }

    private static async Task<HealthReportEntry> ComprobarAsync(string cadena)
    {
        await using var proveedor = Proveedor(cadena);

        var informe = await proveedor
            .GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(TestContext.Current.CancellationToken);
        return informe.Entries["oracle"];
    }
}
