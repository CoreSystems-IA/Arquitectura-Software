using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using July.Services.Conversaciones.Contracts;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.Shared.Clients;

/// <summary>MS-04. El token de servicio de estas llamadas es de Seguridad (SCRUM-62): DelegatingHandler.</summary>
public sealed class ProspectosHttp(HttpClient cliente) : IProspectos
{
    public async Task<ProspectoRespuesta> CrearAsync(
        Guid idProspecto,
        TipoCanal canal,
        string? telefono,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/prospectos"),
                new
                {
                    idProspecto,
                    canal,
                    telefono,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<ProspectoRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<ProspectoRespuesta> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/prospectos/{idProspecto}"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<ProspectoRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task RegistrarConsentimientoAsync(
        Guid idProspecto,
        bool aceptado,
        string versionAviso,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta($"v1/prospectos/{idProspecto}/consentimiento"),
                new { aceptado, versionAviso },
                cancelacion
            )
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task ConsultarSocioAsync(Guid idProspecto, CancellationToken cancelacion)
    {
        // La condición queda en MS-04; MS-02 no la usa ni se la muestra al prospecto.
        using var respuesta = await cliente
            .PostAsync(Respuestas.Ruta($"v1/prospectos/{idProspecto}/consulta-socio"), null, cancelacion)
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task<Rechazo?> RegistrarIdentidadAsync(
        Guid idProspecto,
        CampoSolicitud campo,
        string valor,
        CancellationToken cancelacion
    )
    {
        var propiedad = campo switch
        {
            CampoSolicitud.Nombres => "nombres",
            CampoSolicitud.Cedula => "cedula",
            CampoSolicitud.Correo => "correo",
            CampoSolicitud.Telefono => "telefono",
            _ => throw new ArgumentOutOfRangeException(nameof(campo), campo, "No es un dato de identidad."),
        };
        using var respuesta = await cliente
            .PatchAsJsonAsync(
                Respuestas.Ruta($"v1/prospectos/{idProspecto}/identidad"),
                new Dictionary<string, string> { [propiedad] = valor },
                cancelacion
            )
            .ConfigureAwait(false);

        // 400: el dato no vale. 502: el core no respondió. Lo demás se reintenta.
        if (respuesta.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.BadGateway))
        {
            respuesta.EnsureSuccessStatusCode();
            return null;
        }

        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(cancelacion).ConfigureAwait(false);
        return new(problema.GetProperty("codigo").GetString()!, problema.GetProperty("title").GetString()!);
    }
}

/// <summary>MS-05.</summary>
public sealed class LeadsHttp(HttpClient cliente) : ILeads
{
    public async Task<LeadRespuesta> RegistrarAsync(
        Guid idProspecto,
        Guid idConversacion,
        string linea,
        string necesidad,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/leads"),
                new
                {
                    idProspecto,
                    idConversacion,
                    linea,
                    necesidad,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<LeadRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<LeadLeido> ObtenerAsync(Guid idLead, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/leads/{idLead}"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<LeadLeido>(cancelacion).ConfigureAwait(false);
    }

    public async Task IniciarCapturaAsync(Guid idLead, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .PostAsync(Respuestas.Ruta($"v1/leads/{idLead}/captura"), null, cancelacion)
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task<Rechazo?> ElegirLineaAsync(Guid idLead, string linea, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .PutAsJsonAsync(Respuestas.Ruta($"v1/leads/{idLead}/linea"), new { linea }, cancelacion)
            .ConfigureAwait(false);
        if (await respuesta.RechazoAsync(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return rechazo;
        }

        respuesta.EnsureSuccessStatusCode();
        return null;
    }
}

/// <summary>MS-06.</summary>
public sealed class SolicitudesHttp(HttpClient cliente) : ISolicitudes
{
    public async Task<Contestacion<SolicitudRespuesta>> IniciarAsync(
        Guid idSolicitud,
        Guid idLead,
        Guid idProspecto,
        string linea,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/solicitudes"),
                new
                {
                    idSolicitud,
                    idLead,
                    idProspecto,
                    linea,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return await respuesta.ContestarAsync<SolicitudRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<SolicitudRespuesta?> ObtenerAsync(Guid idSolicitud, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/solicitudes/{idSolicitud}"), cancelacion)
            .ConfigureAwait(false);
        return respuesta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await respuesta.LeerAsync<SolicitudRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<Contestacion<CambioLineaRespuesta>> CambiarLineaAsync(
        Guid idSolicitud,
        string linea,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PutAsJsonAsync(Respuestas.Ruta($"v1/solicitudes/{idSolicitud}/linea"), new { linea }, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.ContestarAsync<CambioLineaRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task ElegirAsync(Guid idSolicitud, Guid idSimulacion, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .PutAsJsonAsync(
                Respuestas.Ruta($"v1/solicitudes/{idSolicitud}/simulacion-elegida"),
                new { idSimulacion },
                cancelacion
            )
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }

    public async Task<CampoSolicitud?> CampoPendienteAsync(Guid idSolicitud, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/solicitudes/{idSolicitud}/campo-pendiente"), cancelacion)
            .ConfigureAwait(false);
        return (await respuesta.LeerAsync<Pendiente>(cancelacion).ConfigureAwait(false)).CampoPendiente;
    }

    public async Task<RegistroRespuesta> RegistrarAsync(
        Guid idSolicitud,
        IReadOnlyList<DatoSolicitud> datos,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PutAsJsonAsync(Respuestas.Ruta($"v1/solicitudes/{idSolicitud}/datos"), new { datos }, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<RegistroRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<string> ResumenAsync(Guid idSolicitud, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/solicitudes/{idSolicitud}/resumen"), cancelacion)
            .ConfigureAwait(false);
        return (await respuesta.LeerAsync<Texto>(cancelacion).ConfigureAwait(false)).Resumen;
    }

    public async Task ConfirmarAsync(Guid idSolicitud, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .PostAsync(Respuestas.Ruta($"v1/solicitudes/{idSolicitud}/confirmacion"), null, cancelacion)
            .ConfigureAwait(false);
        respuesta.EnsureSuccessStatusCode();
    }

    private sealed record Pendiente(CampoSolicitud? CampoPendiente);

    private sealed record Texto(string Resumen);
}

/// <summary>MS-03.</summary>
public sealed class ComprensionHttp(HttpClient cliente) : IComprension
{
    public async Task<IntencionRespuesta> DetectarAsync(
        Guid idConversacion,
        string texto,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(Respuestas.Ruta("v1/intenciones"), new { idConversacion, texto }, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<IntencionRespuesta>(cancelacion).ConfigureAwait(false);
    }
}

/// <summary>Lectura de MS-08.</summary>
public sealed class CatalogoLineasHttp(HttpClient cliente) : ICatalogoLineas
{
    public async Task<LineaCondiciones> ObtenerAsync(string codigo, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/lineas-credito/{Uri.EscapeDataString(codigo)}"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<LineaCondiciones>(cancelacion).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LineaOferta>> VigentesAsync(CancellationToken cancelacion) =>
        await cliente
            .GetFromJsonAsync<List<LineaOferta>>(Respuestas.Ruta("v1/lineas-credito"), cancelacion)
            .ConfigureAwait(false)
        ?? throw new InvalidOperationException("MS-08 respondió sin líneas.");

    public async Task<IReadOnlyList<string>?> RequisitosAsync(
        string codigo,
        CondicionSocio condicion,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .GetAsync(
                Respuestas.Ruta(
                    $"v1/lineas-credito/{Uri.EscapeDataString(codigo)}/requisitos?condicion={ValorCls.De(condicion)}"
                ),
                cancelacion
            )
            .ConfigureAwait(false);
        return respuesta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await respuesta.LeerAsync<List<string>>(cancelacion).ConfigureAwait(false);
    }
}

/// <summary>MS-07.</summary>
public sealed class SimulacionesHttp(HttpClient cliente) : ISimulaciones
{
    public async Task<IReadOnlyList<SimulacionRespuesta>> ListarAsync(Guid idSolicitud, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/simulaciones?solicitud={idSolicitud}"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<List<SimulacionRespuesta>>(cancelacion).ConfigureAwait(false);
    }

    public async Task<Contestacion<SimulacionRespuesta>> CalcularAsync(
        Guid idSimulacion,
        Guid idSolicitud,
        string linea,
        decimal monto,
        int plazo,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/simulaciones"),
                new
                {
                    idSimulacion,
                    idSolicitud,
                    linea,
                    monto,
                    plazo,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return await respuesta.ContestarAsync<SimulacionRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CuotaRespuesta>> TablaAsync(Guid idSimulacion, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/simulaciones/{idSimulacion}/amortizacion"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<List<CuotaRespuesta>>(cancelacion).ConfigureAwait(false);
    }

    public async Task<SimulacionRespuesta?> AlternativaAsync(
        Guid idBase,
        Guid idSimulacion,
        decimal capacidadPago,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta($"v1/simulaciones/{idBase}/alternativa"),
                new { idSimulacion, capacidadPago },
                cancelacion
            )
            .ConfigureAwait(false);
        return await respuesta.RechazoAsync(cancelacion).ConfigureAwait(false) is null
            ? (await respuesta.LeerAsync<Alternativa>(cancelacion).ConfigureAwait(false)).Simulacion
            : null;
    }

    private sealed record Alternativa(SimulacionRespuesta? Simulacion);
}

/// <summary>MS-09.</summary>
public sealed class PrecalificacionesHttp(HttpClient cliente) : IPrecalificaciones
{
    public async Task<Contestacion<PrecalificacionRespuesta>> PrecalificarAsync(
        Guid idSolicitud,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(Respuestas.Ruta("v1/precalificaciones"), new { idSolicitud }, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.ContestarAsync<PrecalificacionRespuesta>(cancelacion).ConfigureAwait(false);
    }
}

/// <summary>MS-10.</summary>
public sealed class AgendaHttp(HttpClient cliente) : IAgenda
{
    public async Task<IReadOnlyList<AgenciaRespuesta>> AgenciasAsync(CancellationToken cancelacion)
    {
        using var respuesta = await cliente.GetAsync(Respuestas.Ruta("v1/agencias"), cancelacion).ConfigureAwait(false);
        return await respuesta.LeerAsync<List<AgenciaRespuesta>>(cancelacion).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DateTimeOffset>?> HorariosAsync(
        string agencia,
        DateTimeOffset desde,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .GetAsync(
                Respuestas.Ruta(
                    $"v1/agencias/{Uri.EscapeDataString(agencia)}/horarios?desde={desde.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}"
                ),
                cancelacion
            )
            .ConfigureAwait(false);
        return respuesta.StatusCode == HttpStatusCode.NotFound
            ? null
            : (await respuesta.LeerAsync<Libres>(cancelacion).ConfigureAwait(false)).Horarios;
    }

    public async Task<Contestacion<CitaRespuesta>> ReservarAsync(
        Guid idCita,
        Guid idLead,
        string agencia,
        DateTimeOffset fechaHora,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(
                Respuestas.Ruta("v1/citas"),
                new
                {
                    idCita,
                    idLead,
                    agencia,
                    fechaHora,
                },
                cancelacion
            )
            .ConfigureAwait(false);
        return respuesta.StatusCode == HttpStatusCode.NotFound
            ? new(null, new("MS10.AGENCIA_NO_ENCONTRADA", "La agencia ya no está disponible."))
            : await respuesta.ContestarAsync<CitaRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<Contestacion<CitaRespuesta>> ConfirmarAsync(Guid idCita, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .PostAsync(Respuestas.Ruta($"v1/citas/{idCita}/confirmacion"), null, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.ContestarAsync<CitaRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<Contestacion<CitaRespuesta>> ReprogramarAsync(
        Guid idCita,
        DateTimeOffset fechaHora,
        CancellationToken cancelacion
    )
    {
        using var respuesta = await cliente
            .PostAsJsonAsync(Respuestas.Ruta($"v1/citas/{idCita}/reprogramacion"), new { fechaHora }, cancelacion)
            .ConfigureAwait(false);
        return await respuesta.ContestarAsync<CitaRespuesta>(cancelacion).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CitaRespuesta>> CitasAsync(Guid idLead, CancellationToken cancelacion)
    {
        using var respuesta = await cliente
            .GetAsync(Respuestas.Ruta($"v1/citas?lead={idLead}"), cancelacion)
            .ConfigureAwait(false);
        return await respuesta.LeerAsync<List<CitaRespuesta>>(cancelacion).ConfigureAwait(false);
    }

    private sealed record Libres(IReadOnlyList<DateTimeOffset> Horarios);
}

internal static class Respuestas
{
    public static async Task<T> LeerAsync<T>(this HttpResponseMessage respuesta, CancellationToken cancelacion)
    {
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(cancelacion).ConfigureAwait(false)
            ?? throw new InvalidOperationException("La respuesta llegó vacía.");
    }

    /// <summary>El 409 de negocio; <c>null</c> si no lo es. Los «…CAMBIO» son choques técnicos: se reintentan.</summary>
    public static async Task<Rechazo?> RechazoAsync(this HttpResponseMessage respuesta, CancellationToken cancelacion)
    {
        if (respuesta.StatusCode != HttpStatusCode.Conflict)
        {
            return null;
        }

        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(cancelacion).ConfigureAwait(false);
        var codigo = problema.GetProperty("codigo").GetString()!;
        if (codigo.EndsWith("CAMBIO", StringComparison.Ordinal))
        {
            respuesta.EnsureSuccessStatusCode();
        }

        return new(codigo, problema.GetProperty("title").GetString()!);
    }

    public static async Task<Contestacion<T>> ContestarAsync<T>(
        this HttpResponseMessage respuesta,
        CancellationToken cancelacion
    )
        where T : class =>
        await respuesta.RechazoAsync(cancelacion).ConfigureAwait(false) is { } rechazo
            ? new(null, rechazo)
            : new(await respuesta.LeerAsync<T>(cancelacion).ConfigureAwait(false));

    public static Uri Ruta(string ruta) => new(ruta, UriKind.Relative);
}
