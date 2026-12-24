using System.Security.Cryptography;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Leads.Models;

/// <summary>CLS-01 <c>Lead</c>. Solo MS-05 lo escribe.</summary>
public sealed class Lead
{
    public const int LargoLinea = 20;
    public const int LargoNecesidad = 2000;
    public const int LargoNumero = 20;

    // Sin 0/O ni 1/I/L: el prospecto dicta o copia el número.
    private const string Alfabeto = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    private Lead() { }

    public Guid IdLead { get; private set; }

    public string NumeroSeguimiento { get; private set; } = string.Empty;

    public Guid IdProspecto { get; private set; }

    public Guid IdConversacion { get; private set; }

    public string LineaCodigo { get; private set; } = string.Empty;

    public string Necesidad { get; private set; } = string.Empty;

    public EstadoLead Estado { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    /// <summary>CLS-01 <c>registrar</c>: las referencias a otros servicios son su identificador (DAT-01 7.5).</summary>
    public static Lead Registrar(Guid idProspecto, Guid idConversacion, string linea, string necesidad)
    {
        if (idProspecto == Guid.Empty)
        {
            throw new ArgumentException("Falta el prospecto.", nameof(idProspecto));
        }

        if (idConversacion == Guid.Empty)
        {
            throw new ArgumentException("Falta la conversación.", nameof(idConversacion));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(linea);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(linea.Length, LargoLinea, nameof(linea));
        ArgumentException.ThrowIfNullOrWhiteSpace(necesidad);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(necesidad.Length, LargoNecesidad, nameof(necesidad));

        return new Lead
        {
            IdLead = Guid.CreateVersion7(),
            NumeroSeguimiento = "PJL-" + RandomNumberGenerator.GetString(Alfabeto, 8),
            IdProspecto = idProspecto,
            IdConversacion = idConversacion,
            LineaCodigo = linea,
            Necesidad = necesidad,
            Estado = EstadoLead.Nuevo,
            FechaRegistro = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Flujo 2, paso 2: NUEVO pasa a EN_CAPTURA. <c>false</c> si ya estaba o iba más adelante.</summary>
    public bool IniciarCaptura()
    {
        if (Estado != EstadoLead.Nuevo)
        {
            return false;
        }

        Estado = EstadoLead.EnCaptura;
        return true;
    }

    /// <summary>CLS-01 <c>elegirLinea</c> (pasos 58 y 59, A8). <c>false</c> si el lead ya no la admite.</summary>
    public bool ElegirLinea(string linea)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linea);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(linea.Length, LargoLinea, nameof(linea));
        if (!AdmiteLinea)
        {
            return false;
        }

        LineaCodigo = linea;
        return true;
    }

    public bool AdmiteLinea => Estado is EstadoLead.Nuevo or EstadoLead.EnCaptura or EstadoLead.Precalificado;

    /// <summary>
    /// No está en CLS-01, que atribuye el cambio a <c>SolicitudCredito.precalificar()</c>. Devuelve
    /// <c>false</c> si el lead ya pasó de esa etapa: un evento tardío no lo devuelve atrás.
    /// </summary>
    public bool Precalificar()
    {
        if (!AdmiteLinea)
        {
            return false;
        }

        Estado = EstadoLead.Precalificado;
        return true;
    }
}
