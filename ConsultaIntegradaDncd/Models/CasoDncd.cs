using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ConsultaIntegradaDncd.Models;

/// <summary>Caso tal como lo devuelve nuestra API (GET /api/casos).</summary>
public class CasoDncd
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("numeroExpediente")] public string NumeroExpediente { get; set; } = string.Empty;
    [JsonPropertyName("nombreCiudadano")] public string NombreCiudadano { get; set; } = string.Empty;
    [JsonPropertyName("documentoIdentidad")] public string DocumentoIdentidad { get; set; } = string.Empty;
    [JsonPropertyName("tipoCaso")] public string TipoCaso { get; set; } = string.Empty;
    [JsonPropertyName("descripcion")] public string Descripcion { get; set; } = string.Empty;
    [JsonPropertyName("fecha")] public string Fecha { get; set; } = string.Empty;
    [JsonPropertyName("estado")] public string Estado { get; set; } = string.Empty;
}

/// <summary>
/// Formulario para registrar un caso. El número de expediente no se escribe:
/// lo asigna la API siguiendo la secuencia de la base de datos.
/// </summary>
public class NuevoCasoForm
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    [JsonPropertyName("nombre_ciudadano")]
    public string NombreCiudadano { get; set; } = string.Empty;

    [Required(ErrorMessage = "La cédula es obligatoria.")]
    [RegularExpression(@"^[\s.\-]*(\d[\s.\-]*){11}$", ErrorMessage = "La cédula debe tener 11 dígitos (ej. 001-1234567-8).")]
    [JsonPropertyName("documento_identidad")]
    public string DocumentoIdentidad { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo de caso es obligatorio.")]
    [StringLength(100, ErrorMessage = "Máximo 100 caracteres.")]
    [JsonPropertyName("tipo_caso")]
    public string TipoCaso { get; set; } = string.Empty;

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(2000, MinimumLength = 5, ErrorMessage = "La descripción debe tener entre 5 y 2000 caracteres.")]
    [JsonPropertyName("descripcion")]
    public string Descripcion { get; set; } = string.Empty;
}

/// <summary>Resultado de una operación contra nuestra API.</summary>
public class ResultadoOperacion<T>
{
    public bool Exito { get; init; }
    public string Mensaje { get; init; } = string.Empty;
    public int? CodigoHttp { get; init; }
    public T? Datos { get; init; }

    public static ResultadoOperacion<T> Ok(T? datos, string mensaje = "", int? codigo = 200) =>
        new() { Exito = true, Datos = datos, Mensaje = mensaje, CodigoHttp = codigo };

    public static ResultadoOperacion<T> Fallo(string mensaje, int? codigo = null) =>
        new() { Exito = false, Mensaje = mensaje, CodigoHttp = codigo };
}
