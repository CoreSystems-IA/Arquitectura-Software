using July.Services.Agenda.Models;

namespace July.Services.Agenda.Dtos.V1;

public sealed record AgenciaDto(string Codigo, string Nombre, bool Activa)
{
    public static AgenciaDto De(Agencia a)
    {
        ArgumentNullException.ThrowIfNull(a);
        return new(a.Codigo, a.Nombre, a.Activa);
    }
}

public sealed record HorariosDto(string Agencia, IReadOnlyList<DateTimeOffset> Horarios);
