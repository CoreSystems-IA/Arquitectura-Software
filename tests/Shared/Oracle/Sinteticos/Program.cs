using System.Text.Json;
using July.Services.Precalificaciones.Models;
using July.Services.Shared.Enumeraciones;
using July.Services.Simulaciones.Models;
using July.Services.Simulaciones.ValueObjects;

// Valores de prueba de MS09. Las fórmulas y la tabla de decisión pertenecen a Backend.
var instante = new DateTimeOffset(2027, 1, 6, 15, 0, 0, TimeSpan.Zero);
var regla = ReglaNegocio.Publicar(Id(9), "v2", 0.15m, 18, 75, 0.9m, Id(12), instante);
var linea = new LineaVigente("DEMO", Id(8), "v2", 0.12m, [12], 100m, 5000m, 0m, 0m);
object[] escenarios = [Generar(2000m, 1), Generar(2250m, 2), Generar(2500m, 3)];
Console.WriteLine(
    JsonSerializer.Serialize(
        new
        {
            linea,
            regla.Parametros,
            escenarios,
        }
    )
);

object Generar(decimal monto, int indice)
{
    var simulacion = Simulacion.Calcular(
        Id(7 + (100 * indice)),
        Id(6 + (100 * indice)),
        linea,
        monto,
        linea.Plazos.Single(),
        OrigenSimulacion.Solicitada,
        instante.AddMinutes(5)
    );
    const decimal ingresos = 1400m;
    const int edad = 35;
    var solicitud = new SolicitudCredito(
        simulacion.IdSolicitud,
        simulacion.IdSimulacion,
        ingresos,
        simulacion.CuotaMensual,
        edad,
        CondicionSocio.Socio
    );
    var resultado = solicitud.Precalificar(regla);
    if (resultado == ResultadoPrecalificacion.ARevisar)
    {
        solicitud.DerivarARevision();
    }

    return new
    {
        simulacion,
        ingresos,
        edad,
        resultado,
        solicitud.CapacidadPago,
        solicitud.NumeroCasoRevision,
    };
}

static Guid Id(int numero) => Guid.Parse(FormattableString.Invariant($"01a30001-0058-7000-8000-{numero:x12}"));
