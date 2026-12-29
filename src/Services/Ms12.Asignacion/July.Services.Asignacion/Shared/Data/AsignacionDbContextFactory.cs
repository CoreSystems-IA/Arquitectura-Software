using System.Security.Cryptography;
using July.BuildingBlocks.Security.Cifrado;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace July.Services.Asignacion.Shared.Data;

/// <summary>Solo para <c>dotnet ef</c>: el esquema no depende de las llaves ni de una base de datos.</summary>
public sealed class AsignacionDbContextFactory : IDesignTimeDbContextFactory<AsignacionDbContext>
{
    public AsignacionDbContext CreateDbContext(string[] args)
    {
        var llave = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Cifrado:Llaves:1"] = llave, ["Cifrado:LlaveIndice"] = llave }
            )
            .Build();
        var opciones = new DbContextOptionsBuilder<AsignacionDbContext>()
            .UseOracle("Data Source=//localhost/FREEPDB1", oracle =>
                oracle.MigrationsHistoryTable("__EFMigrationsHistory", "MS12")
            )
            .Options;
        return new AsignacionDbContext(opciones, new CifradorColumna(new ProveedorLlavesConfiguracion(configuracion)));
    }
}
