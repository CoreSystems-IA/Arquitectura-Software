using System.Data;
using July.BuildingBlocks.Security.Cifrado;
using Microsoft.Extensions.Configuration;
using Oracle.ManagedDataAccess.Client;

namespace July.Oracle.Cifrado;

/// <summary>Ensayo de integración exclusivo de la base efímera de SCRUM-56.</summary>
internal static class Program
{
    private const string Cedula = "ID SINTETICO";
    private const string Telefono = "TEL SINTETICO";

    private static int Main()
    {
        try
        {
            var configuracion = new ConfigurationBuilder().AddJsonStream(Console.OpenStandardInput()).Build();
            var llaves = new ProveedorLlavesConfiguracion(configuracion);
            var cifrador = new CifradorColumna(llaves);
            using var identidad = Abrir(configuracion, "PRUEBA_IDENTIDAD");
            using var busqueda = Abrir(configuracion, "PRUEBA_BUSQUEDA");
            VerificarPermisos(busqueda);
            ExigirRechazo(() => VerificarAusencia(busqueda, new byte[31]), 20081);
            if (llaves.VersionVigente == 1)
            {
                Insertar(identidad, cifrador);
            }

            var id = Buscar(busqueda, cifrador.Indice(" id  sintetico "));
            VerificarAusencia(busqueda, cifrador.Indice("OTRO"));
            var anterior = Leer(identidad, id, cifrador, 1);
            if (llaves.VersionVigente == 2)
            {
                Renovar(identidad, id, anterior, cifrador);
                ExigirRechazo(() => Renovar(identidad, id, anterior, cifrador), 20082);
                var actual = Leer(identidad, id, cifrador, 2);
                Exigir(
                    !anterior.Cedula.SequenceEqual(actual.Cedula) && !anterior.Telefono.SequenceEqual(actual.Telefono)
                );
                Exigir(Buscar(busqueda, cifrador.Indice(Cedula)).SequenceEqual(id));
            }

            Console.WriteLine("Identidad cifrada, consulta por HMAC y lectura autorizada correctas.");
            return 0;
        }
        catch (OracleException error)
        {
            Console.Error.WriteLine($"Oracle rechazó la operación con código {error.Number}.");
            return 1;
        }
        catch (Exception error)
            when (error
                    is InvalidOperationException
                        or ArgumentException
                        or System.Security.Cryptography.CryptographicException
            )
        {
            Console.Error.WriteLine("Fallo de verificación de identidad o configuración.");
            return 1;
        }
    }

    private static OracleConnection Abrir(IConfiguration configuracion, string usuario)
    {
        var puerto = configuracion.GetValue<ushort>("Puerto");
        var cadena = new OracleConnectionStringBuilder
        {
            DataSource = $"127.0.0.1:{puerto}/FREEPDB1",
            UserID = usuario,
            Password = configuracion[usuario] ?? throw new InvalidOperationException(),
            Pooling = false,
        };
        var conexion = new OracleConnection(cadena.ConnectionString);
        conexion.Open();
        return conexion;
    }

    private static void Exigir(bool condicion)
    {
        if (!condicion)
        {
            throw new InvalidOperationException("Incumplimiento del contrato de MS04.");
        }
    }

    private static void ExigirRechazo(Action operacion, int codigo)
    {
        try
        {
            operacion();
        }
        catch (OracleException error) when (error.Number == codigo)
        {
            return;
        }

        throw new InvalidOperationException("La operación debía ser rechazada.");
    }

    private static void VerificarPermisos(OracleConnection busqueda)
    {
        using var comando = busqueda.CreateCommand();
        comando.CommandText = "SELECT cedula_indice FROM ms04.prospecto WHERE 1=0";
        ExigirRechazo(() => comando.ExecuteScalar(), 942);
        comando.CommandText = "SELECT telefono_cifrado FROM ms04.v_identidad_cifrada WHERE 1=0";
        ExigirRechazo(() => comando.ExecuteScalar(), 942);
    }

    private static void Insertar(OracleConnection conexion, CifradorColumna cifrador)
    {
        using var transaccion = conexion.BeginTransaction();
        using var comando = conexion.CreateCommand();
        comando.BindByName = true;
        comando.CommandText = """
            INSERT INTO ms04.prospecto (id_prospecto, canal, condicion_socio, consentimiento_aceptado,
                creado_en, cedula_cifrada, cedula_indice, cedula_origen, telefono_cifrado, telefono_indice, telefono_origen)
            VALUES (SYS_GUID(), 'WEB', 'POR_VERIFICAR', 0, SYSTIMESTAMP, :cedula, :ic, 'DECLARADO',
                :telefono, :it, 'DECLARADO')
            """;
        Agregar(comando, "cedula", cifrador.Cifrar(Cedula));
        Agregar(comando, "ic", cifrador.Indice(Cedula));
        Agregar(comando, "telefono", cifrador.Cifrar(Telefono));
        Agregar(comando, "it", cifrador.Indice(Telefono));
        Exigir(comando.ExecuteNonQuery() == 1);
        transaccion.Commit();
    }

    private static void Agregar(OracleCommand comando, string nombre, byte[] valor) =>
        comando.Parameters.Add(nombre, OracleDbType.Raw).Value = valor;

    private static OracleCommand Consulta(OracleConnection conexion, byte[] indice)
    {
        var comando = conexion.CreateCommand();
        comando.CommandType = CommandType.StoredProcedure;
        comando.CommandText = "MS04.BUSCAR_POR_CEDULA";
        Agregar(comando, "p_indice", indice);
        comando.Parameters.Add("p_filas", OracleDbType.RefCursor).Direction = ParameterDirection.Output;
        return comando;
    }

    private static byte[] Buscar(OracleConnection conexion, byte[] indice)
    {
        using var comando = Consulta(conexion, indice);
        using var lector = comando.ExecuteReader();
        Exigir(lector.Read() && lector.FieldCount == 3);
        var id = (byte[])lector.GetValue(0);
        Exigir(lector.GetString(1) == "***" && lector.GetString(2) == "***" && !lector.Read());
        return id;
    }

    private static void VerificarAusencia(OracleConnection conexion, byte[] indice)
    {
        using var comando = Consulta(conexion, indice);
        using var lector = comando.ExecuteReader();
        Exigir(!lector.Read());
    }

    private static (byte[] Cedula, byte[] Telefono) Leer(
        OracleConnection conexion,
        byte[] id,
        CifradorColumna cifrador,
        byte version
    )
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText =
            "SELECT cedula_cifrada, telefono_cifrado FROM ms04.v_identidad_cifrada WHERE id_prospecto = :id";
        Agregar(comando, "id", id);
        using var lector = comando.ExecuteReader();
        Exigir(lector.Read());
        var cedula = (byte[])lector.GetValue(0);
        var telefono = (byte[])lector.GetValue(1);
        Exigir(cedula[0] == version && telefono[0] == version);
        Exigir(cifrador.Descifrar(cedula) == Cedula && cifrador.Descifrar(telefono) == Telefono);
        return (cedula, telefono);
    }

    private static void Renovar(
        OracleConnection conexion,
        byte[] id,
        (byte[] Cedula, byte[] Telefono) anterior,
        CifradorColumna cifrador
    )
    {
        using var transaccion = conexion.BeginTransaction();
        using var comando = conexion.CreateCommand();
        comando.CommandType = CommandType.StoredProcedure;
        comando.CommandText = "MS04.RENOVAR_IDENTIDAD";
        Agregar(comando, "p_id", id);
        Agregar(comando, "p_cedula_anterior", anterior.Cedula);
        Agregar(comando, "p_telefono_anterior", anterior.Telefono);
        Agregar(comando, "p_cedula", cifrador.Cifrar(cifrador.Descifrar(anterior.Cedula)));
        Agregar(comando, "p_telefono", cifrador.Cifrar(cifrador.Descifrar(anterior.Telefono)));
        comando.ExecuteNonQuery();
        transaccion.Commit();
    }
}
