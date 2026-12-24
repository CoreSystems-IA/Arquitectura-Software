namespace July.Services.Agenda.Models;

/// <summary>Un horario que publica el Personal de agencia. No está en DAT-02.</summary>
public sealed class HorarioAgencia
{
    public HorarioAgencia(string agencia, DateTimeOffset fechaHora, Guid publicadoPor, DateTimeOffset publicadoEn)
    {
        Agencia = agencia;
        FechaHora = fechaHora.ToUniversalTime();
        PublicadoPor = publicadoPor;
        PublicadoEn = publicadoEn;
    }

    private HorarioAgencia() { }

    public string Agencia { get; private set; } = string.Empty;

    public DateTimeOffset FechaHora { get; private set; }

    public Guid PublicadoPor { get; private set; }

    public DateTimeOffset PublicadoEn { get; private set; }
}
