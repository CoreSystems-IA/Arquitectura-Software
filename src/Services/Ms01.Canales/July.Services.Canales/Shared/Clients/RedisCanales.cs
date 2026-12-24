using System.Text.Json;
using July.Services.Canales.Contracts;
using July.Services.Canales.Features;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace July.Services.Canales.Shared.Clients;

/// <summary>
/// Cola de entrada en un Stream con grupo de consumidores. Sin MAXLEN: recortar perdería mensajes. Lo
/// confirmado se borra, así que el largo del stream es lo pendiente.
/// </summary>
public sealed class ColaEntradaRedis(IConnectionMultiplexer redis, IOptions<OpcionesCanales> opciones) : IColaEntrada
{
    public const string Clave = "ms01:entrada";

    private const string Grupo = "ms01";
    private const string Campo = "m";

    // Si falla el XADD se quita la marca: el reintento del emisor no puede tomarse por duplicado.
    private const string Encolar = """
        if not redis.call('SET', KEYS[1], '1', 'NX', 'EX', ARGV[1]) then return 0 end
        local r = redis.pcall('XADD', KEYS[2], '*', ARGV[2], ARGV[3])
        if type(r) == 'table' and r.err then
            redis.call('DEL', KEYS[1])
            return r
        end
        return 1
        """;

    private const string Confirmar = """
        redis.call('XACK', KEYS[1], ARGV[1], unpack(ARGV, 2))
        return redis.call('XDEL', KEYS[1], unpack(ARGV, 2))
        """;

    private static readonly TimeSpan Deduplicacion = TimeSpan.FromDays(7);

    // Un JSON al que le faltan campos es tan ilegible como uno roto.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    // shortcut: los consumidores de réplicas muertas quedan en el grupo; borrarlos si llegan a estorbar.
    private readonly string _consumidor = $"{Environment.MachineName}:{Guid.NewGuid():N}";

    public async Task<bool> EncolarAsync(MensajeEnCola mensaje, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        var resultado = await redis
            .GetDatabase()
            .ScriptEvaluateAsync(
                Encolar,
                ["ms01:visto:" + mensaje.IdExterno, Clave],
                [(long)Deduplicacion.TotalSeconds, Campo, JsonSerializer.Serialize(mensaje, Json)]
            )
            .ConfigureAwait(false);
        return (long)resultado == 1;
    }

    public async Task<IReadOnlyList<EntradaCola>> LeerAsync(int maximo, CancellationToken cancelacion)
    {
        try
        {
            return await LeerDelGrupoAsync(maximo).ConfigureAwait(false);
        }
        catch (RedisServerException ex) when (ex.Message.StartsWith("NOGROUP", StringComparison.Ordinal))
        {
            await CrearGrupoAsync().ConfigureAwait(false);
            return await LeerDelGrupoAsync(maximo).ConfigureAwait(false);
        }
    }

    public async Task ConfirmarAsync(IReadOnlyList<string> ids, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return;
        }

        await redis
            .GetDatabase()
            .ScriptEvaluateAsync(Confirmar, [Clave], [Grupo, .. ids.Select(id => (RedisValue)id)])
            .ConfigureAwait(false);
    }

    public Task<long> ContarPendientesAsync(CancellationToken cancelacion) =>
        redis.GetDatabase().StreamLengthAsync(Clave);

    private static EntradaCola Leida(StreamEntry entrada)
    {
        MensajeEnCola? mensaje = null;
        var texto = (string?)entrada[Campo];
        if (texto is not null)
        {
            try
            {
                mensaje = JsonSerializer.Deserialize<MensajeEnCola>(texto, Json);
            }
            catch (JsonException)
            {
                // Ilegible: quien lee la confirma y la descarta.
            }
        }

        return new(entrada.Id.ToString(), mensaje);
    }

    private async Task<IReadOnlyList<EntradaCola>> LeerDelGrupoAsync(int maximo)
    {
        var db = redis.GetDatabase();

        // Pasa a este consumidor lo que otro leyó y no confirmó a tiempo.
        await db.StreamAutoClaimIdsOnlyAsync(
                Clave,
                Grupo,
                _consumidor,
                (long)opciones.Value.InactividadReclamo.TotalMilliseconds,
                "0-0",
                maximo
            )
            .ConfigureAwait(false);

        // Primero lo propio sin confirmar (incluye lo reclamado) y luego lo nuevo.
        var propias = await db.StreamReadGroupAsync(Clave, Grupo, _consumidor, position: "0", count: maximo)
            .ConfigureAwait(false);
        var nuevas =
            propias.Length < maximo
                ? await db.StreamReadGroupAsync(
                        Clave,
                        Grupo,
                        _consumidor,
                        position: StreamPosition.NewMessages,
                        count: maximo - propias.Length
                    )
                    .ConfigureAwait(false)
                : [];
        return [.. propias.Concat(nuevas).Select(Leida)];
    }

    private async Task CrearGrupoAsync()
    {
        try
        {
            await redis
                .GetDatabase()
                .StreamCreateConsumerGroupAsync(Clave, Grupo, position: "0", createStream: true)
                .ConfigureAwait(false);
        }
        catch (RedisServerException ex) when (ex.Message.StartsWith("BUSYGROUP", StringComparison.Ordinal))
        {
            // Lo creó otra réplica.
        }
    }
}

public sealed class SesionesWebRedis(IConnectionMultiplexer redis) : ISesionesWeb
{
    public Task GuardarAsync(string huella, SesionWeb sesion, TimeSpan vigencia, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        return redis.GetDatabase().StringSetAsync($"ms01:sesion:{huella}", sesion.PaginaOrigen, vigencia);
    }

    public async Task<SesionWeb?> LeerAsync(string huella, CancellationToken cancelacion)
    {
        var pagina = await redis.GetDatabase().StringGetAsync($"ms01:sesion:{huella}").ConfigureAwait(false);
        return pagina.IsNull ? null : new(pagina.ToString());
    }
}

public sealed class SalidaWebRedis(IConnectionMultiplexer redis) : ISalidaWeb
{
    public const int Tope = 200;

    private const string Campo = "m";

    private const string Dejar = """
        redis.call('XADD', KEYS[1], 'MAXLEN', '=', ARGV[1], '*', ARGV[3], ARGV[4])
        return redis.call('EXPIRE', KEYS[1], ARGV[2])
        """;

    private static readonly TimeSpan Vigencia = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task DejarAsync(string huellaSesion, MensajeSalida mensaje, CancellationToken cancelacion) =>
        redis
            .GetDatabase()
            .ScriptEvaluateAsync(
                Dejar,
                [Clave(huellaSesion)],
                [Tope, (long)Vigencia.TotalSeconds, Campo, JsonSerializer.Serialize(mensaje, Json)]
            );

    public async Task<IReadOnlyList<EntradaSalida>> LeerAsync(
        string huellaSesion,
        string? desde,
        CancellationToken cancelacion
    )
    {
        var entradas = await redis
            .GetDatabase()
            .StreamReadAsync(Clave(huellaSesion), desde ?? "0-0", Tope)
            .ConfigureAwait(false);
        return
        [
            .. entradas.Select(e => new EntradaSalida(
                e.Id.ToString(),
                JsonSerializer.Deserialize<MensajeSalida>((string)e[Campo]!, Json)!
            )),
        ];
    }

    private static string Clave(string huellaSesion) => $"ms01:salida:{huellaSesion}";
}

public sealed class AvisosEsperaRedis(IConnectionMultiplexer redis) : IAvisosEspera
{
    public Task<bool> MarcarAsync(string remitente, TimeSpan vigencia, CancellationToken cancelacion) =>
        redis.GetDatabase().StringSetAsync($"ms01:aviso:{remitente}", "1", vigencia, When.NotExists);
}
