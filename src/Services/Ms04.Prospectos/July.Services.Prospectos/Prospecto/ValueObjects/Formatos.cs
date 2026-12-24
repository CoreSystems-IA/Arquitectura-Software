using System.Text.RegularExpressions;

namespace July.Services.Prospectos.ValueObjects;

/// <summary>Formatos de los datos de identidad.</summary>
public static partial class Formatos
{
    public const int LargoNombres = 150;
    public const int LargoCorreo = 254;
    public const int LargoVersionAviso = 20;

    /// <summary>Cédula ecuatoriana: provincia 01–24 o 30, tercer dígito menor que 6 y verificador módulo 10.</summary>
    public static bool EsCedula(string? valor)
    {
        if (valor is not { Length: 10 } || !valor.All(char.IsAsciiDigit))
        {
            return false;
        }

        var provincia = ((valor[0] - '0') * 10) + (valor[1] - '0');
        if (provincia is not ((>= 1 and <= 24) or 30) || valor[2] >= '6')
        {
            return false;
        }

        var suma = 0;
        for (var i = 0; i < 9; i++)
        {
            var producto = (valor[i] - '0') * (i % 2 == 0 ? 2 : 1);
            suma += producto > 9 ? producto - 9 : producto;
        }

        return (10 - (suma % 10)) % 10 == valor[9] - '0';
    }

    public static bool EsTelefono(string? valor) => valor is not null && Celular().IsMatch(valor);

    public static bool EsCorreo(string? valor) => valor is { Length: <= LargoCorreo } && Correo().IsMatch(valor);

    [GeneratedRegex(@"^09[0-9]{8}\z")]
    private static partial Regex Celular();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+\z")]
    private static partial Regex Correo();
}
