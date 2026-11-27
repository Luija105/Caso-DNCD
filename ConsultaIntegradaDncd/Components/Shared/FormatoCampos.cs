using System.Text.RegularExpressions;

namespace ConsultaIntegradaDncd.Components.Shared;

/// <summary>Utilidades para mostrar los campos de los registros en la interfaz.</summary>
public static partial class FormatoCampos
{
    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex Mayuscula();

    /// <summary>"numeroExpediente" / "numero_expediente" → "Numero expediente"</summary>
    public static string Titulo(string campo)
    {
        var texto = Mayuscula().Replace(campo.Replace('_', ' '), " $1").Trim();
        return texto.Length == 0 ? campo : char.ToUpper(texto[0]) + texto[1..].ToLower();
    }

    // Campos que identifican mejor un registro, en orden de preferencia.
    private static readonly string[] CamposIdentificadores =
        { "expediente", "ficha", "cuenta", "caso", "numero", "id" };

    /// <summary>Texto corto que identifica el registro (ej. "Expediente EXP-2026-001").</summary>
    public static string Identificador(IReadOnlyDictionary<string, string> registro)
    {
        foreach (var clave in CamposIdentificadores)
        {
            var campo = registro.Keys.FirstOrDefault(k =>
                k.Replace("_", "").Contains(clave, StringComparison.OrdinalIgnoreCase));
            if (campo is not null && !string.IsNullOrWhiteSpace(registro[campo]))
                return $"{Titulo(campo)} {registro[campo]}";
        }
        return "Registro";
    }
}
