using System.Reflection;
using NetArchTest.Rules;

namespace Tests.Shared.Reglas;

/// <summary>
/// Reglas de capas y dependencias de un servicio en Vertical Slice (SAD-06; SAD-07, sección 5). Cada
/// comprobación devuelve los tipos que la incumplen y exige que haya tipos que revisar.
/// </summary>
public sealed class ReglasServicio(Assembly ensamblado, string raiz)
{
    private static readonly string[] Servicios =
    [
        "Canales",
        "Conversacion",
        "Comprension",
        "Prospectos",
        "Leads",
        "Solicitud",
        "Simulacion",
        "Catalogo",
        "Precalificacion",
        "Agenda",
        "Entrega",
        "Asignacion",
        "Notificaciones",
        "Auditoria",
    ];

    /// <summary>Models y ValueObjects no conocen infraestructura ni el resto del servicio.</summary>
    public IReadOnlyList<string> Dominio() =>
        Incumplen(
            [$"{raiz}.Models", $"{raiz}.ValueObjects"],
            [
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore",
                "RabbitMQ",
                "Oracle",
                $"{raiz}.Features",
                $"{raiz}.Data",
                $"{raiz}.Contracts",
                $"{raiz}.Dtos",
                $"{raiz}.Shared",
            ]
        );

    public IReadOnlyList<string> Features() =>
        Incumplen([$"{raiz}.Features"], [$"{raiz}.Data", $"{raiz}.Shared.Data", $"{raiz}.Shared.Clients"]);

    public IReadOnlyList<string> Contracts() =>
        Incumplen([$"{raiz}.Contracts"], [$"{raiz}.Data", $"{raiz}.Features", $"{raiz}.Shared"]);

    /// <summary>R-D3: de los demás servicios solo se conoce lo que está en <c>July.Services.Shared</c>.</summary>
    public IReadOnlyList<string> OtrosServicios() =>
        Incumplen([raiz], [.. Servicios.Select(s => $"July.Services.{s}").Where(s => s != raiz)]);

    private List<string> Incumplen(string[] espacios, string[] prohibidas)
    {
        var fallos = new List<string>();
        foreach (var espacio in espacios)
        {
            var tipos = Types.InAssembly(ensamblado).That().ResideInNamespace(espacio);
            if (!tipos.GetTypes().Any() && !espacio.EndsWith(".ValueObjects", StringComparison.Ordinal))
            {
                fallos.Add($"No hay tipos en {espacio}");
            }

            fallos.AddRange(
                Types
                    .InAssembly(ensamblado)
                    .That()
                    .ResideInNamespace(espacio)
                    .ShouldNot()
                    .HaveDependencyOnAny(prohibidas)
                    .GetResult()
                    .FailingTypeNames
                    ?? []
            );
        }

        return fallos;
    }
}
