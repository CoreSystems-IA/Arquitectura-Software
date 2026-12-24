using System.Text.Json;
using System.Text.RegularExpressions;
using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Core.Results;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Dtos.V1;
using July.Services.Catalogo.Models;
using July.Services.Shared.Catalogo;

namespace July.Services.Catalogo.Features.PublicarLinea.V1;

public sealed record PublicarLineaPeticion(
    Guid? IdLineaVersion,
    string? Codigo,
    string? Nombre,
    decimal? MontoMinimo,
    decimal? MontoMaximo,
    IReadOnlyList<int>? Plazos,
    IReadOnlyList<string>? PalabrasClave,
    IReadOnlyList<string>? Requisitos,
    IReadOnlyList<string>? RequisitosAfiliacion,
    decimal? SeguroTasaMensual,
    decimal? CargosFijos
)
{
    /// <summary>Solo para rechazarla.</summary>
    public JsonElement Tasa { get; init; }

    public DatosLinea Datos() =>
        new(
            Nombre!,
            MontoMinimo!.Value,
            MontoMaximo!.Value,
            Plazos!,
            PalabrasClave!,
            Requisitos ?? [],
            RequisitosAfiliacion ?? [],
            SeguroTasaMensual ?? 0,
            CargosFijos ?? 0
        );
}

public sealed record PublicarLineaComando(PublicarLineaPeticion Peticion, Guid PublicadoPor) : ICommand<LineaDto>;

/// <summary>Lo que la base restringe (DAT-02), con mensajes por campo.</summary>
public sealed partial class PublicarLineaValidador : AbstractValidator<PublicarLineaPeticion>
{
    private const decimal Maximo = 999_999_999_999.99m; // NUMBER(14,2)
    private const string Obligatorio = "Es obligatorio.";

    public PublicarLineaValidador()
    {
        RuleFor(p => p.Tasa)
            .Must(t => t.ValueKind == JsonValueKind.Undefined)
            .WithMessage("La tasa no se edita en el catálogo: se cambia en la base de conocimiento.");
        RuleFor(p => p.IdLineaVersion).Must(id => id is { } v && v != Guid.Empty).WithMessage(Obligatorio);
        RuleFor(p => p.Codigo)
            .Must(c => c is not null && FormaCodigo().IsMatch(c))
            .WithMessage("Mayúsculas, dígitos y guion bajo, hasta 20 caracteres.");
        RuleFor(p => p.Nombre)
            .NotEmpty()
            .WithMessage(Obligatorio)
            .MaximumLength(LineaCredito.LargoNombre)
            .WithMessage($"Admite hasta {LineaCredito.LargoNombre} caracteres.");
        RuleFor(p => p.MontoMinimo)
            .Must(m => m is > 0 and <= Maximo && DosDecimales(m.Value))
            .WithMessage("Es mayor que 0, con hasta 2 decimales.");
        RuleFor(p => p.MontoMaximo)
            .Must((p, m) => m is > 0 and <= Maximo && DosDecimales(m.Value) && !(m < p.MontoMinimo))
            .WithMessage("No es menor que el monto mínimo, con hasta 2 decimales.");
        RuleFor(p => p.Plazos)
            .Must(l =>
                l is { Count: > 0 } && l.All(p => p is > 0 and <= short.MaxValue) && l.Distinct().Count() == l.Count
            )
            .WithMessage("Al menos un plazo en meses, mayor que 0 y sin repetir.");
        RuleFor(p => p.PalabrasClave)
            .Must(l =>
                l is { Count: > 0 }
                && Textos(l, LineaCredito.LargoPalabra)
                && l.Distinct(StringComparer.OrdinalIgnoreCase).Count() == l.Count
            )
            .WithMessage($"Al menos una palabra clave de hasta {LineaCredito.LargoPalabra} caracteres, sin repetir.");
        RuleFor(p => p.Requisitos)
            .Must(l => l is null || Textos(l, LineaCredito.LargoRequisito))
            .WithMessage($"Cada requisito tiene de 1 a {LineaCredito.LargoRequisito} caracteres.");
        RuleFor(p => p.RequisitosAfiliacion)
            .Must(l => l is null || Textos(l, LineaCredito.LargoRequisito))
            .WithMessage($"Cada requisito tiene de 1 a {LineaCredito.LargoRequisito} caracteres.");
        RuleFor(p => p.SeguroTasaMensual)
            .Must(s => s is null || (s is >= 0 and < 1 && decimal.Round(s.Value, 4) == s))
            .WithMessage("Es una fracción mensual de 0 a menos de 1, con hasta 4 decimales.");
        RuleFor(p => p.CargosFijos)
            .Must(c => c is null || (c is >= 0 and <= Maximo && DosDecimales(c.Value)))
            .WithMessage("No es negativo y tiene hasta 2 decimales.");
    }

    private static bool DosDecimales(decimal valor) => decimal.Round(valor, 2) == valor;

    private static bool Textos(IReadOnlyList<string> textos, int largo) =>
        textos.All(t => !string.IsNullOrWhiteSpace(t) && t.Length <= largo);

    [GeneratedRegex(@"^(?=.*[A-Z0-9])[A-Z0-9_]{1,20}\z")]
    private static partial Regex FormaCodigo();
}

/// <summary>El Área de productos y crédito publica una versión: la anterior deja de estar vigente.</summary>
public sealed class PublicarLineaManejador(ILineaRepositorio lineas, IEventPublisher publicador, TimeProvider reloj)
    : ICommandHandler<PublicarLineaComando, LineaDto>
{
    private const int Intentos = 3;

    public async Task<Result<LineaDto>> HandleAsync(PublicarLineaComando comando, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.PublicadoPor == Guid.Empty)
        {
            return Error.Prohibido("MS08.SIN_COLABORADOR", "El token no identifica a un colaborador.");
        }

        var peticion = comando.Peticion;
        var (id, codigo, datos) = (peticion.IdLineaVersion!.Value, peticion.Codigo!, peticion.Datos());
        var clave = LineaTasa.Normalizar(codigo);

        // Se repite si otra publicación o un cambio de tasa se adelantó.
        for (var intento = 0; intento < Intentos; intento++)
        {
            if (await lineas.ObtenerVersionAsync(id, cancelacion).ConfigureAwait(false) is { } previa)
            {
                return previa.Coincide(codigo, datos, comando.PublicadoPor)
                    ? LineaDto.De(previa)
                    : Error.Conflicto("MS08.LINEA_EXISTENTE", "Ese identificador ya está en uso.");
            }

            var codigos = await lineas.CodigosAsync(cancelacion).ConfigureAwait(false);
            if (codigos.Any(c => c != codigo && LineaTasa.Normalizar(c) == clave))
            {
                return Error.Conflicto(
                    "MS08.CODIGO_AMBIGUO",
                    "Otra línea tiene un código que solo cambia en los guiones bajos."
                );
            }

            var tasa = await lineas.TasaAsync(clave, cancelacion).ConfigureAwait(false);
            if (tasa is null)
            {
                return Error.Conflicto(
                    "MS08.SIN_TASA",
                    $"Falta aprobar el parámetro «{LineaTasa.Parametro(codigo)}» en la base de conocimiento."
                );
            }

            var anteriores = await lineas.ContarVersionesAsync(codigo, cancelacion).ConfigureAwait(false);
            var vigente = await lineas.BuscarVigenteAsync(codigo, cancelacion).ConfigureAwait(false);
            var nueva = LineaCredito.Publicar(
                id,
                codigo,
                $"v{anteriores + 1}",
                tasa.Tasa,
                datos,
                comando.PublicadoPor,
                reloj.GetUtcNow()
            );
            if (!codigos.Contains(codigo))
            {
                lineas.Agregar(new Linea(codigo));
            }

            vigente?.Retirar();
            tasa.Usar();
            lineas.Agregar(nueva);
            await publicador
                .PublishAsync(new CatalogoPublicado(codigo, id, nueva.Version, nueva.Tasa), cancelacion)
                .ConfigureAwait(false);
            if (await lineas.GuardarAsync(cancelacion).ConfigureAwait(false))
            {
                return LineaDto.De(nueva);
            }
        }

        return Error.Conflicto("MS08.LINEA_CAMBIO", "La línea cambió mientras se publicaba; vuelva a intentarlo.");
    }
}
