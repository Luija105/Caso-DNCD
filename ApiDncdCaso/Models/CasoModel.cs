using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ApiDncdCaso.Models
{
    /// <summary>
    /// Datos para crear un caso (POST /api/casos). El número de expediente NO se envía:
    /// lo genera la API siguiendo la secuencia de la base de datos (EXP-AAAA-NNN).
    /// </summary>
    public class CasoDto
    {
        [JsonPropertyName("numero_expediente")]
        public string NumeroExpediente { get; set; } = string.Empty;

        [Required(ErrorMessage = "El nombre del ciudadano es obligatorio.")]
        [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
        [JsonPropertyName("nombre_ciudadano")]
        public string NombreCiudadano { get; set; } = string.Empty;

        [Required(ErrorMessage = "El documento de identidad es obligatorio.")]
        [RegularExpression(@"^[\s.\-]*(\d[\s.\-]*){11}$",
            ErrorMessage = "La cédula debe tener 11 dígitos (con o sin guiones).")]
        [JsonPropertyName("documento_identidad")]
        public string DocumentoIdentidad { get; set; } = string.Empty;

        [Required(ErrorMessage = "El tipo de caso es obligatorio.")]
        [StringLength(100, ErrorMessage = "El tipo de caso admite hasta 100 caracteres.")]
        [JsonPropertyName("tipo_caso")]
        public string TipoCaso { get; set; } = string.Empty;

        [Required(ErrorMessage = "La descripción es obligatoria.")]
        [StringLength(2000, MinimumLength = 5, ErrorMessage = "La descripción debe tener entre 5 y 2000 caracteres.")]
        [JsonPropertyName("descripcion")]
        public string Descripcion { get; set; } = string.Empty;
    }

    /// <summary>Datos para cambiar el estado de un caso (PATCH /api/casos/{id}/estado).</summary>
    public class CambioEstadoDto
    {
        public static readonly string[] EstadosValidos = { "Abierto", "En proceso", "Cerrado" };

        [Required(ErrorMessage = "El estado es obligatorio.")]
        [JsonPropertyName("estado")]
        public string Estado { get; set; } = string.Empty;
    }
}
