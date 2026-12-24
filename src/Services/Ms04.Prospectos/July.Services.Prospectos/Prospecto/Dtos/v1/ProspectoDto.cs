using July.Services.Prospectos.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Prospectos.Dtos.V1;

public sealed record ProspectoDto(
    Guid IdProspecto,
    TipoCanal Canal,
    string? Nombres,
    OrigenDato? NombresOrigen,
    string? Cedula,
    OrigenDato? CedulaOrigen,
    string? Telefono,
    OrigenDato? TelefonoOrigen,
    string? Correo,
    OrigenDato? CorreoOrigen,
    CondicionSocio CondicionSocio,
    DateOnly? FechaIngresoSocio,
    int? Edad,
    string? ActividadRegistrada,
    DateTimeOffset? SocioConsultadoEn,
    bool ConsentimientoAceptado,
    string? VersionAviso,
    DateTimeOffset? FechaConsentimiento,
    DateTimeOffset CreadoEn
)
{
    public static ProspectoDto De(Prospecto p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new(
            p.IdProspecto,
            p.Canal,
            p.Nombres,
            p.NombresOrigen,
            p.Cedula,
            p.CedulaOrigen,
            p.Telefono,
            p.TelefonoOrigen,
            p.Correo,
            p.CorreoOrigen,
            p.CondicionSocio,
            p.FechaIngresoSocio,
            p.Edad,
            p.ActividadRegistrada,
            p.SocioConsultadoEn,
            p.ConsentimientoAceptado,
            p.VersionAviso,
            p.FechaConsentimiento,
            p.CreadoEn
        );
    }
}

public sealed record SocioDto(CondicionSocio CondicionSocio, DateOnly? FechaIngresoSocio);
