using System.Text.Json;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Catalogo.Models;
using July.Services.Catalogo.Shared.Data;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace July.Services.Catalogo.Shared.Clients;

/// <summary>
/// Caché del catálogo vigente en Redis (SAD-05). Solo <see cref="VigentesAsync"/> sale de la caché; lo que se
/// escribe se lee siempre de Oracle. La clave lleva una generación que cada guardado confirmado avanza, así una
/// lectura que empezó antes no deja datos viejos a la vista. Sin Redis se lee de Oracle.
/// </summary>
public sealed partial class RepositorioConCache : ILineaRepositorio
{
    public const string ClaveGeneracion = "ms08:generacion";

    // Tope de antigüedad si Redis no responde justo al invalidar.
    private static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ILineaRepositorio _lineas;
    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RepositorioConCache> _registro;

    public RepositorioConCache(
        ILineaRepositorio lineas,
        CatalogoDbContext contexto,
        IConnectionMultiplexer redis,
        ILogger<RepositorioConCache> registro
    )
    {
        ArgumentNullException.ThrowIfNull(contexto);
        (_lineas, _redis, _registro) = (lineas, redis, registro);

        // Cubre los dos caminos que confirman: GuardarAsync y el consumidor de la tasa, que guarda el contexto.
        contexto.SavedChanges += (_, _) => Invalidar();
    }

    /// <summary>Las de la caché son de solo lectura: no traen quién las publicó ni cuándo.</summary>
    public async Task<IReadOnlyList<LineaCredito>> VigentesAsync(CancellationToken cancelacion)
    {
        RedisKey clave = default;
        try
        {
            var db = _redis.GetDatabase();
            clave = "ms08:vigentes:" + (long)await db.StringGetAsync(ClaveGeneracion).ConfigureAwait(false);
            var guardado = await db.StringGetAsync(clave).ConfigureAwait(false);
            if (!guardado.IsNull)
            {
                return [.. JsonSerializer.Deserialize<LineaDto[]>((string)guardado!, Json)!.Select(Linea)];
            }
        }
        catch (Exception ex) when (ex is RedisException or RedisTimeoutException)
        {
            SinCache(_registro, ex);
            return await _lineas.VigentesAsync(cancelacion).ConfigureAwait(false);
        }

        var vigentes = await _lineas.VigentesAsync(cancelacion).ConfigureAwait(false);
        try
        {
            var texto = JsonSerializer.Serialize(vigentes.Select(LineaDto.De), Json);
            await _redis.GetDatabase().StringSetAsync(clave, texto, Vigencia).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is RedisException or RedisTimeoutException)
        {
            SinCache(_registro, ex);
        }

        return vigentes;
    }

    public Task<LineaCredito?> BuscarVigenteAsync(string codigo, CancellationToken cancelacion) =>
        _lineas.BuscarVigenteAsync(codigo, cancelacion);

    public Task<LineaCredito?> ObtenerVersionAsync(Guid idLineaVersion, CancellationToken cancelacion) =>
        _lineas.ObtenerVersionAsync(idLineaVersion, cancelacion);

    public Task<IReadOnlyList<string>> CodigosAsync(CancellationToken cancelacion) => _lineas.CodigosAsync(cancelacion);

    public Task<int> ContarVersionesAsync(string codigo, CancellationToken cancelacion) =>
        _lineas.ContarVersionesAsync(codigo, cancelacion);

    public Task<LineaTasa?> TasaAsync(string clave, CancellationToken cancelacion) =>
        _lineas.TasaAsync(clave, cancelacion);

    public void Agregar(LineaCredito version) => _lineas.Agregar(version);

    public void Agregar(Linea linea) => _lineas.Agregar(linea);

    public void Agregar(LineaTasa tasa) => _lineas.Agregar(tasa);

    public Task<bool> GuardarAsync(CancellationToken cancelacion) => _lineas.GuardarAsync(cancelacion);

    private static LineaCredito Linea(LineaDto l) =>
        LineaCredito.Publicar(
            l.IdLineaVersion,
            l.Codigo,
            l.Version,
            l.Tasa,
            new(
                l.Nombre,
                l.MontoMinimo,
                l.MontoMaximo,
                l.Plazos,
                l.PalabrasClave,
                l.Requisitos,
                l.RequisitosAfiliacion,
                l.SeguroTasaMensual,
                l.CargosFijos
            ),
            Guid.Empty,
            default
        );

    [LoggerMessage(Level = LogLevel.Warning, Message = "La caché del catálogo en Redis no responde.")]
    private static partial void SinCache(ILogger registro, Exception ex);

    private void Invalidar()
    {
        try
        {
            _redis.GetDatabase().StringIncrement(ClaveGeneracion);
        }
        catch (Exception ex) when (ex is RedisException or RedisTimeoutException)
        {
            // Ya está confirmado: no se puede fallar aquí.
            SinCache(_registro, ex);
        }
    }
}
