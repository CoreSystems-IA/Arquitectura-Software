using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.Extensions.Options;

namespace July.Services.Prospectos.Shared.Clients;

/// <summary>Socios ficticios de la sección <c>SistemaCore</c>.</summary>
public sealed class DatosSistemaCoreSimulado
{
    public List<SocioSimulado> Socios { get; init; } = [];

    public List<string> CedulasNoValidas { get; init; } = [];
}

public sealed class SocioSimulado
{
    public string? Cedula { get; init; }

    public string? Telefono { get; init; }

    public string? Nombres { get; init; }

    public string? Correo { get; init; }

    public DateOnly? FechaIngreso { get; init; }

    public int? Edad { get; init; }

    public string? Actividad { get; init; }
}

/// <summary>Sistema core simulado, sin red.</summary>
public sealed class SistemaCoreSimulado(IOptions<DatosSistemaCoreSimulado> datos) : ISistemaCore
{
    public Task<bool> ValidarCedulaAsync(string cedula, CancellationToken cancelacion) =>
        Task.FromResult(!datos.Value.CedulasNoValidas.Contains(cedula));

    public Task<CondicionSocio> ConsultarSocioAsync(Prospecto prospecto, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(prospecto);

        // Con cédula se busca solo por cédula: un teléfono ajeno no debe traer los datos de otro socio.
        var socio = datos.Value.Socios.Find(s =>
            prospecto.Cedula is not null ? s.Cedula == prospecto.Cedula : s.Telefono == prospecto.Telefono
        );
        if (socio is null)
        {
            prospecto.CompletarDesdeCore(CondicionSocio.NoSocio);
        }
        else
        {
            prospecto.CompletarDesdeCore(
                CondicionSocio.Socio,
                socio.FechaIngreso,
                socio.Nombres,
                socio.Cedula,
                socio.Correo,
                socio.Edad,
                socio.Actividad
            );
        }

        return Task.FromResult(prospecto.CondicionSocio);
    }
}
