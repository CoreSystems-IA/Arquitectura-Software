using July.Services.Prospectos.ValueObjects;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Prospectos.Models;

/// <summary>CLS-01 <c>Prospecto</c>, con las columnas de origen y de control de DAT-01.</summary>
public sealed class Prospecto
{
    private Prospecto() { }

    public Guid IdProspecto { get; private set; }

    /// <summary>El prospecto pertenece a un solo canal (CA1). Falta en CLS-01 y DAT-01.</summary>
    public TipoCanal Canal { get; private set; }

    public string? Nombres { get; private set; }

    public OrigenDato? NombresOrigen { get; private set; }

    public string? Cedula { get; private set; }

    public OrigenDato? CedulaOrigen { get; private set; }

    public string? Telefono { get; private set; }

    public OrigenDato? TelefonoOrigen { get; private set; }

    public string? Correo { get; private set; }

    public OrigenDato? CorreoOrigen { get; private set; }

    public CondicionSocio CondicionSocio { get; private set; } = CondicionSocio.PorVerificar;

    public DateOnly? FechaIngresoSocio { get; private set; }

    public int? Edad { get; private set; }

    public string? ActividadRegistrada { get; private set; }

    public DateTimeOffset? SocioConsultadoEn { get; private set; }

    public bool ConsentimientoAceptado { get; private set; }

    public string? VersionAviso { get; private set; }

    public DateTimeOffset? FechaConsentimiento { get; private set; }

    public DateTimeOffset CreadoEn { get; private set; }

    /// <summary>
    /// No está en CLS-01: es el efecto de composición de su regla 10. El teléfono de WhatsApp lo trae el canal,
    /// por eso se guarda antes del consentimiento; el de la web solo entra con la identidad.
    /// </summary>
    public static Prospecto Crear(Guid idProspecto, TipoCanal canal, string? telefono = null)
    {
        if (idProspecto == Guid.Empty)
        {
            throw new ArgumentException("Falta el identificador.", nameof(idProspecto));
        }

        if (canal == TipoCanal.Whatsapp ? !Formatos.EsTelefono(telefono) : telefono is not null)
        {
            throw new ArgumentException("El teléfono no corresponde al canal.", nameof(telefono));
        }

        return new Prospecto
        {
            IdProspecto = idProspecto,
            Canal = canal,
            Telefono = telefono,
            TelefonoOrigen = telefono is null ? null : OrigenDato.Declarado,
            CreadoEn = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Repetir la misma respuesta al mismo aviso no cambia la fecha.</summary>
    public void RegistrarConsentimiento(bool aceptado, string versionAviso)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(versionAviso);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(versionAviso.Length, Formatos.LargoVersionAviso);
        if (FechaConsentimiento is not null && ConsentimientoAceptado == aceptado && VersionAviso == versionAviso)
        {
            return;
        }

        ConsentimientoAceptado = aceptado;
        VersionAviso = versionAviso;
        FechaConsentimiento = DateTimeOffset.UtcNow;
    }

    /// <summary>Datos que entrega el prospecto. Los nulos no cambian nada.</summary>
    public void RegistrarIdentidad(string? nombres, string? cedula, string? correo, string? telefono)
    {
        ExigirConsentimiento();
        Comprobar(nombres, cedula, correo);
        if (telefono is not null && !Formatos.EsTelefono(telefono))
        {
            throw new ArgumentException("Teléfono no válido.", nameof(telefono));
        }

        if (telefono is not null && Canal == TipoCanal.Whatsapp && telefono != Telefono)
        {
            throw new InvalidOperationException("El teléfono de WhatsApp es el del canal.");
        }

        // Con otra cédula, lo que dijo el core era de otra persona.
        if (cedula is not null && Cedula is not null && cedula != Cedula)
        {
            CondicionSocio = CondicionSocio.PorVerificar;
            FechaIngresoSocio = null;
            Edad = null;
            ActividadRegistrada = null;
            SocioConsultadoEn = null;
        }

        // El mismo valor conserva su origen: repetir un dato del core no lo vuelve declarado.
        if (nombres is not null && nombres != Nombres)
        {
            (Nombres, NombresOrigen) = (nombres, OrigenDato.Declarado);
        }

        if (cedula is not null && cedula != Cedula)
        {
            (Cedula, CedulaOrigen) = (cedula, OrigenDato.Declarado);
        }

        if (correo is not null && correo != Correo)
        {
            (Correo, CorreoOrigen) = (correo, OrigenDato.Declarado);
        }

        if (telefono is not null && telefono != Telefono)
        {
            (Telefono, TelefonoOrigen) = (telefono, OrigenDato.Declarado);
        }
    }

    /// <summary>Respuesta del sistema core (pasos 30 y 31). Se comprueba todo antes de cambiar algo.</summary>
    public void CompletarDesdeCore(
        CondicionSocio condicionSocio,
        DateOnly? fechaIngresoSocio = null,
        string? nombres = null,
        string? cedula = null,
        string? correo = null,
        int? edad = null,
        string? actividadRegistrada = null
    )
    {
        ExigirConsentimiento();
        Comprobar(nombres, cedula, correo);
        if (fechaIngresoSocio is not null && condicionSocio != CondicionSocio.Socio)
        {
            throw new ArgumentException("Solo un socio tiene fecha de ingreso.", nameof(fechaIngresoSocio));
        }

        if (edad is < 0 or > 120)
        {
            throw new ArgumentOutOfRangeException(nameof(edad));
        }

        CondicionSocio = condicionSocio;
        FechaIngresoSocio = fechaIngresoSocio;
        Edad = edad ?? Edad;
        ActividadRegistrada = actividadRegistrada ?? ActividadRegistrada;
        SocioConsultadoEn = DateTimeOffset.UtcNow;
        if (nombres is not null)
        {
            (Nombres, NombresOrigen) = (nombres, OrigenDato.Core);
        }

        if (cedula is not null)
        {
            (Cedula, CedulaOrigen) = (cedula, OrigenDato.Core);
        }

        if (correo is not null)
        {
            (Correo, CorreoOrigen) = (correo, OrigenDato.Core);
        }
    }

    private static void Comprobar(string? nombres, string? cedula, string? correo)
    {
        if (nombres is not null && (string.IsNullOrWhiteSpace(nombres) || nombres.Length > Formatos.LargoNombres))
        {
            throw new ArgumentException("Nombres no válidos.", nameof(nombres));
        }

        if (cedula is not null && !Formatos.EsCedula(cedula))
        {
            throw new ArgumentException("Cédula no válida.", nameof(cedula));
        }

        if (correo is not null && !Formatos.EsCorreo(correo))
        {
            throw new ArgumentException("Correo no válido.", nameof(correo));
        }
    }

    /// <summary>Regla R1.</summary>
    private void ExigirConsentimiento()
    {
        if (!ConsentimientoAceptado)
        {
            throw new InvalidOperationException("Sin consentimiento no se registran datos personales.");
        }
    }
}
