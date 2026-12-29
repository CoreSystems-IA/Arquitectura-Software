namespace July.Services.Asignacion.Features;

public sealed class OpcionesAsignacion
{
    public const string Seccion = "Asignacion";

    /// <summary>Cuánto se espera la cita antes de asignar sin agencia.</summary>
    public TimeSpan EsperaCita { get; set; } = TimeSpan.FromHours(24);
}
