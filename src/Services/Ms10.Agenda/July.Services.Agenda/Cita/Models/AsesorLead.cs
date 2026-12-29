namespace July.Services.Agenda.Models;

/// <summary>
/// Quién atiende el lead, tal como lo dijo MS-12 (no está en DAT-02). La cita puede no existir aún.
/// </summary>
public sealed class AsesorLead
{
    private AsesorLead() { }

    public Guid IdLead { get; private set; }

    public Guid IdAsesor { get; private set; }

    public DateTimeOffset AsignadoEn { get; private set; }

    /// <summary>Cuándo se cerró el lead; desde entonces no se le programan recordatorios.</summary>
    public DateTimeOffset? CerradoEn { get; private set; }

    /// <summary>Token de concurrencia.</summary>
    public int Version { get; private set; }

    public static AsesorLead Nuevo(Guid idLead, Guid idAsesor, DateTimeOffset asignadoEn) =>
        new()
        {
            IdLead = idLead,
            IdAsesor = idAsesor,
            AsignadoEn = asignadoEn,
        };

    public void Cerrar(DateTimeOffset en)
    {
        if (CerradoEn is null)
        {
            CerradoEn = en;
            Version++;
        }
    }

    /// <summary>Un aviso viejo no pisa al nuevo.</summary>
    public void Cambiar(Guid idAsesor, DateTimeOffset asignadoEn)
    {
        if (asignadoEn > AsignadoEn)
        {
            (IdAsesor, AsignadoEn) = (idAsesor, asignadoEn);
            Version++;
        }
    }
}
