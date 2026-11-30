using System.Text.RegularExpressions;

namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Validación y formato de cédulas ficticias (11 dígitos).
/// Todas estas formas se reconocen como LA MISMA cédula:
///   00112345678 · 001-1234567-8 · 001 1234567 8 · 001.1234567.8 · " 001-1234567-8 "
/// </summary>
public static partial class CedulaValidator
{
    // Solo dígitos y separadores (guion, espacio, punto), con exactamente 11 dígitos.
    [GeneratedRegex(@"^[\s.\-]*(\d[\s.\-]*){11}$")]
    private static partial Regex FormatoCedula();

    public const string MensajeFormato = "La cédula debe tener 11 dígitos (ej. 00112345678 o 001-1234567-8).";

    /// <summary>Devuelve null si es válida, o el mensaje de validación.</summary>
    public static string? Validar(string? cedula)
    {
        if (string.IsNullOrWhiteSpace(cedula))
            return "Debe introducir un número de cédula.";

        if (!FormatoCedula().IsMatch(cedula))
            return MensajeFormato;

        return null;
    }

    public static bool EsValida(string? cedula) => Validar(cedula) is null;

    /// <summary>00112345678</summary>
    public static string Normalizar(string cedula) =>
        new(cedula.Where(char.IsDigit).ToArray());

    /// <summary>001-1234567-8</summary>
    public static string ConGuiones(string cedula)
    {
        var d = Normalizar(cedula);
        return d.Length == 11 ? $"{d[..3]}-{d.Substring(3, 7)}-{d[10..]}" : cedula.Trim();
    }

    /// <summary>
    /// Máscara mientras se escribe: ignora todo lo que no sea número, limita a 11 dígitos
    /// y pone los guiones solos. "00112345678" → "001-1234567-8"; "0011" → "001-1".
    /// </summary>
    public static string Mascara(string? texto)
    {
        var d = new string((texto ?? string.Empty).Where(char.IsDigit).Take(11).ToArray());
        return d.Length switch
        {
            <= 3 => d,
            <= 10 => $"{d[..3]}-{d[3..]}",
            _ => $"{d[..3]}-{d.Substring(3, 7)}-{d[10..]}"
        };
    }

    /// <summary>Si el texto es una cédula válida la devuelve como 001-1234567-8; si no, la deja igual.</summary>
    public static string? Presentar(string? cedula) =>
        cedula is not null && EsValida(cedula) ? ConGuiones(cedula) : cedula;

    public static string Formatear(string cedula, string formato) =>
        string.Equals(formato, "ConGuiones", StringComparison.OrdinalIgnoreCase)
            ? ConGuiones(cedula)
            : Normalizar(cedula);

    /// <summary>
    /// Formatos a probar contra una API: "SinGuiones", "ConGuiones" o "Automatico"
    /// (primero sin guiones y, si no hay registros, con guiones).
    /// </summary>
    public static IReadOnlyList<string> FormatosAProbar(string cedula, string formato) =>
        string.Equals(formato, "ConGuiones", StringComparison.OrdinalIgnoreCase) ? new[] { ConGuiones(cedula) }
        : string.Equals(formato, "SinGuiones", StringComparison.OrdinalIgnoreCase) ? new[] { Normalizar(cedula) }
        : new[] { Normalizar(cedula), ConGuiones(cedula) };
}
