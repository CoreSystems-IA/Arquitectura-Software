using July.Services.Agenda.Models;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Agenda.Dtos.V1;

public sealed record CitaDto(Guid IdCita, Guid IdLead, string Agencia, DateTimeOffset FechaHora, EstadoCita Estado)
{
    public static CitaDto De(Cita c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return new(c.IdCita, c.IdLead, c.Agencia, c.FechaHora, c.Estado);
    }
}
