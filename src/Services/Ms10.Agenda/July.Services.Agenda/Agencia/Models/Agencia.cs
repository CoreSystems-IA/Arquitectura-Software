namespace July.Services.Agenda.Models;

/// <summary>Catálogo de agencias (DAT-02 <c>agencia</c>, propuesta B-10).</summary>
public sealed class Agencia
{
    public const int LargoCodigo = 10;
    public const int LargoNombre = 120;

    public Agencia(string codigo, string nombre, bool activa)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        Codigo = codigo;
        Actualizar(nombre, activa);
    }

    private Agencia() { }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public bool Activa { get; private set; }

    public void Actualizar(string nombre, bool activa)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        (Nombre, Activa) = (nombre, activa);
    }
}
