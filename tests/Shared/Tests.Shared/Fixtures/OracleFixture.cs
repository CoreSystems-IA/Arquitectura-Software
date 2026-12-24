using System.Security.Cryptography;
using Oracle.ManagedDataAccess.Client;
using Testcontainers.Oracle;
using Xunit;

namespace Tests.Shared.Fixtures;

/// <summary>
/// Oracle Database Free en un contenedor, con la misma imagen que docker-compose y Aspire. Se comparte por
/// ensamblado (<c>[assembly: AssemblyFixture]</c>) y solo hay uno a la vez en el equipo, aunque corran
/// varios ejecutables de prueba en paralelo.
/// </summary>
public sealed class OracleFixture : IAsyncLifetime
{
    private readonly string _clave = "P" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
    private OracleContainer? _contenedor;
    private FileStream? _candado;

    /// <summary>Cadena de conexión del usuario de la aplicación en FREEPDB1.</summary>
    public string CadenaConexion => _contenedor!.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        _candado = await TomarCandadoAsync().ConfigureAwait(false);
        _contenedor = new OracleBuilder("gvenzl/oracle-free:23-slim-faststart").WithPassword(_clave).Build();
        await _contenedor.StartAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Crea el usuario de un esquema con los permisos de <c>deployments/configs/oracle/init/01-usuarios.sh</c>
    /// y devuelve su cadena de conexión.
    /// </summary>
    public async Task<string> CrearEsquemaAsync(string esquema)
    {
        var sistema = new OracleConnectionStringBuilder(CadenaConexion) { UserID = "system", Password = _clave };
        await using var conexion = new OracleConnection(sistema.ConnectionString);
        await conexion.OpenAsync().ConfigureAwait(false);
        string[] sentencias =
        [
            $"CREATE USER {esquema} IDENTIFIED BY \"{_clave}\" DEFAULT TABLESPACE users QUOTA UNLIMITED ON users",
            "GRANT CREATE SESSION, CREATE TABLE, CREATE SEQUENCE, CREATE VIEW, CREATE TRIGGER, CREATE PROCEDURE "
                + $"TO {esquema}",
        ];
        foreach (var sentencia in sentencias)
        {
#pragma warning disable CA2100 // El esquema es una constante de la prueba.
            await using var comando = new OracleCommand(sentencia, conexion);
#pragma warning restore CA2100
            await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        return new OracleConnectionStringBuilder(CadenaConexion)
        {
            UserID = esquema,
            Password = _clave,
        }.ConnectionString;
    }

    public async ValueTask DisposeAsync()
    {
        if (_contenedor is not null)
        {
            await _contenedor.DisposeAsync().ConfigureAwait(false);
        }

        if (_candado is not null)
        {
            await _candado.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task<FileStream> TomarCandadoAsync()
    {
        var ruta = Path.Combine(Path.GetTempPath(), "july-oracle.lock");
        var limite = DateTime.UtcNow.AddMinutes(20);
        while (true)
        {
            try
            {
                return new FileStream(ruta, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < limite)
            {
                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
        }
    }
}
