using System.Linq.Expressions;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Notificaciones.Models;

/// <summary>Quien lee, según su token.</summary>
public sealed record Lector(Guid IdColaborador, List<RolColaborador> Roles, string? Agencia)
{
    /// <summary>
    /// Los dirigidos a él y los de sus roles. Uno al rol AGENCIA con agencia solo lo ve la suya. Es la única
    /// definición de quién ve qué: la usan la consulta y la lectura.
    /// </summary>
    public Expression<Func<Aviso, bool>> Visibles()
    {
        var (yo, roles, agencia) = (IdColaborador, Roles, Agencia);
        return a =>
            a.IdColaborador == yo
            || (
                a.RolDestino != null
                && roles.Contains(a.RolDestino.Value)
                && (a.RolDestino != RolColaborador.Agencia || a.Agencia == null || a.Agencia == agencia)
            );
    }

    public bool Ve(Aviso aviso) => Visibles().Compile()(aviso);
}
