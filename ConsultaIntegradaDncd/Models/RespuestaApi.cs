using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConsultaIntegradaDncd.Models;

/// <summary>
/// Contrato de comunicación acordado entre los cuatro grupos (sección 8):
/// { "success": true, "cedula": "00100000001", "totalRegistros": 2, "data": [ {...}, {...} ] }
/// Los campos de cada registro varían según el dominio, por eso "data" se lee
/// como una lista de objetos JSON genéricos.
/// </summary>
public class RespuestaApi
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("cedula")]
    public string? Cedula { get; set; }

    [JsonPropertyName("totalRegistros")]
    public int? TotalRegistros { get; set; }

    [JsonPropertyName("data")]
    public List<Dictionary<string, JsonElement>>? Data { get; set; }

    // Algunas API devuelven un mensaje de error con distinto nombre.
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("mensaje")]
    public string? Mensaje { get; set; }

    // Formato ProblemDetails de ASP.NET Core: { "title": "...", "detail": "..." }
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    public string? MensajeError =>
        Error ?? Mensaje ?? Message ??
        (Title is null && Detail is null ? null : string.Join(" ", new[] { Title, Detail }.Where(s => !string.IsNullOrWhiteSpace(s))));
}
