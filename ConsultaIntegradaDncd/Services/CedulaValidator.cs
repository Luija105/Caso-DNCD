using System.Text.RegularExpressions;

namespace ConsultaIntegradaDncd.Services;

/// <summary>Validación y formato de cédulas ficticias (11 dígitos).</summary>
public static partial class CedulaValidator
{
    [GeneratedRegex(@"^\d{3}-?\d{7}-?\d$")]
    private static partial Regex FormatoCedula();

    /// <summary>Devuelve null si es válida, o el mensaje de validación.</summary>
    public static string? Validar(string? cedula)
    {
        if (string.IsNullOrWhiteSpace(cedula))
            return "Debe introducir un número de cédula.";

        if (!FormatoCedula().IsMatch(cedula.Trim()))
            return "La cédula debe tener 11 dígitos (ej. 00100000001 o 001-0000000-1).";

        return null;
    }

    /// <summary>00100000001</summary>
    public static string Normalizar(string cedula) =>
        new(cedula.Where(char.IsDigit).ToArray());

    /// <summary>001-0000000-1</summary>
    public static string ConGuiones(string cedula)
    {
        var d = Normalizar(cedula);
        return d.Length == 11 ? $"{d[..3]}-{d.Substring(3, 7)}-{d[10..]}" : d;
    }

    public static string Formatear(string cedula, string formato) =>
        string.Equals(formato, "ConGuiones", StringComparison.OrdinalIgnoreCase)
            ? ConGuiones(cedula)
            : Normalizar(cedula);
}
