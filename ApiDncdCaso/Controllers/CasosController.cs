using Microsoft.AspNetCore.Mvc;
using ApiDncdCaso.Models;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;

[Route("api/[controller]")]
[ApiController]
public class CasosController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<CasosController> _logger;
    private readonly IHttpClientFactory _httpClientFactory;

    public CasosController(IConfiguration configuration, ILogger<CasosController> logger,
                           IHttpClientFactory httpClientFactory)
    {
        _configuration = configuration;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    // Crea un HttpClient (vía IHttpClientFactory) con los encabezados de Supabase.
    private HttpClient? CrearClienteSupabase(out string supabaseUrl)
    {
        supabaseUrl = _configuration["Supabase:Url"] ?? string.Empty;
        var supabaseKey = _configuration["Supabase:Key"];
        if (string.IsNullOrWhiteSpace(supabaseUrl) || string.IsNullOrWhiteSpace(supabaseKey))
        {
            _logger.LogError("Configuración de Supabase incompleta.");
            return null;
        }

        var client = _httpClientFactory.CreateClient("Supabase");
        client.DefaultRequestHeaders.Add("apikey", supabaseKey);
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {supabaseKey}");
        return client;
    }

    private static object RespuestaError(string cedula, string error) => new
    {
        success = false,
        cedula,
        totalRegistros = 0,
        error,
        data = Array.Empty<object>()
    };

    // ─────────────────────────────────────────────────────────────────
    // GET /api/casos?cedula=00100000001
    // Busca por cédula (documento_identidad) o número de expediente.
    // La cédula se acepta con o sin guiones (001-0000000-1 / 00100000001).
    // Devuelve el contrato estándar acordado entre los cuatro grupos.
    // ─────────────────────────────────────────────────────────────────
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? cedula,
                                         [FromQuery] string? documento)
    {
        // Aceptamos 'cedula' o 'documento' como parámetro
        string parametro = (cedula ?? documento ?? string.Empty).Trim();

        // Validación: el parámetro es obligatorio (no se devuelve toda la tabla)
        if (string.IsNullOrWhiteSpace(parametro))
            return BadRequest(RespuestaError("", "Debe indicar el parámetro 'cedula'."));

        // Valores a buscar: cédula sin guiones y con formato 000-0000000-0, o un expediente
        var valores = new List<string>();
        var soloDigitos = new string(parametro.Where(char.IsDigit).ToArray());
        bool esCedula = Regex.IsMatch(parametro, @"^\d{3}-?\d{7}-?\d$");
        bool esExpediente = Regex.IsMatch(parametro, @"^EXP-\d{4}-\d+$", RegexOptions.IgnoreCase);

        if (esCedula)
        {
            valores.Add(soloDigitos);
            valores.Add($"{soloDigitos[..3]}-{soloDigitos.Substring(3, 7)}-{soloDigitos[10..]}");
        }
        else if (esExpediente)
        {
            valores.Add(parametro.ToUpperInvariant());
        }
        else
        {
            return BadRequest(RespuestaError(parametro,
                "Formato inválido. Use una cédula de 11 dígitos (con o sin guiones) o un expediente EXP-AAAA-NNN."));
        }

        string cedulaRespuesta = esCedula ? soloDigitos : parametro.ToUpperInvariant();

        try
        {
            using var client = CrearClienteSupabase(out var supabaseUrl);
            if (client is null)
                return StatusCode(500, RespuestaError(cedulaRespuesta, "Configuración de Supabase incompleta."));

            var lista = Uri.EscapeDataString(string.Join(",", valores.Select(v => $"\"{v}\"")));
            string url = $"{supabaseUrl}/rest/v1/casos_dncd?select=*" +
                         $"&or=(numero_expediente.in.({lista}),documento_identidad.in.({lista}))";

            var response = await client.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Error en Supabase: {error}", errorContent);
                return StatusCode(502, RespuestaError(cedulaRespuesta, "Error al consultar la base de datos."));
            }

            var jsonString = await response.Content.ReadAsStringAsync();
            var registros = JsonSerializer.Deserialize<List<CasoResponseDto>>(jsonString,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<CasoResponseDto>();

            // Respuesta en contrato estándar (sección 8 del documento)
            var resultado = new
            {
                success = true,
                cedula = cedulaRespuesta,
                totalRegistros = registros.Count,
                data = registros.Select(r => new
                {
                    id = r.Id,
                    numeroExpediente = r.NumeroExpediente,
                    nombreCiudadano = r.NombreCiudadano,
                    documentoIdentidad = r.DocumentoIdentidad,
                    tipoCaso = r.TipoCaso,
                    descripcion = r.Descripcion,
                    fecha = r.FechaRegistro.ToString("yyyy-MM-dd"),
                    estado = r.Estado
                })
            };

            return Ok(resultado);
        }
        catch (TaskCanceledException)
        {
            _logger.LogError("Tiempo de espera agotado al consultar Supabase.");
            return StatusCode(504, RespuestaError(cedulaRespuesta, "Tiempo de espera agotado al consultar la base de datos."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción al consultar Supabase.");
            return StatusCode(500, RespuestaError(cedulaRespuesta, "Error interno al procesar la consulta."));
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // POST /api/casos
    // Crea un nuevo caso. Genera automáticamente el número de expediente.
    // ─────────────────────────────────────────────────────────────────
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CasoDto caso)
    {
        using var client = CrearClienteSupabase(out var supabaseUrl);
        if (client is null)
            return StatusCode(500, new { success = false, error = "Configuración de Supabase incompleta." });

        try
        {
            client.DefaultRequestHeaders.Add("Prefer", "return=representation");

            caso.NumeroExpediente = await GenerarNumeroExpedienteAsync(client, supabaseUrl);

            var json = JsonSerializer.Serialize(caso);
            using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await client.PostAsync($"{supabaseUrl}/rest/v1/casos_dncd", content);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Error al crear caso en Supabase: {error}", responseContent);
                return StatusCode((int)response.StatusCode, new { success = false, error = responseContent });
            }

            return Ok(new
            {
                success = true,
                message = "Caso creado exitosamente.",
                numeroExpediente = caso.NumeroExpediente,
                data = JsonSerializer.Deserialize<object>(responseContent)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción al crear caso.");
            return StatusCode(500, new { success = false, error = ex.Message });
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // DELETE /api/casos/{id}
    // Elimina un caso por su ID.
    // ─────────────────────────────────────────────────────────────────
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        using var client = CrearClienteSupabase(out var supabaseUrl);
        if (client is null)
            return StatusCode(500, new { success = false, error = "Configuración de Supabase incompleta." });

        try
        {
            client.DefaultRequestHeaders.Add("Prefer", "return=representation");

            var url = $"{supabaseUrl}/rest/v1/casos_dncd?id=eq.{id}";
            var response = await client.DeleteAsync(url);
            var responseContent = await response.Content.ReadAsStringAsync();

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound ||
                responseContent == "[]")
            {
                return NotFound(new
                {
                    success = false,
                    error = $"No se encontró ningún caso con ID {id}."
                });
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Error al eliminar caso {id}: {error}", id, responseContent);
                return StatusCode((int)response.StatusCode, new { success = false, error = responseContent });
            }

            return Ok(new
            {
                success = true,
                message = $"Caso con ID {id} eliminado exitosamente."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción al eliminar caso {id}.", id);
            return StatusCode(500, new { success = false, error = ex.Message });
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // Genera número de expediente único: EXP-2026-001
    // ─────────────────────────────────────────────────────────────────
    private async Task<string> GenerarNumeroExpedienteAsync(HttpClient client, string supabaseUrl)
    {
        var year = DateTime.UtcNow.Year;
        var url = $"{supabaseUrl}/rest/v1/casos_dncd?select=numero_expediente&numero_expediente=like.EXP-{year}-*";

        var response = await client.GetAsync(url);
        var responseContent = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Error al obtener expedientes existentes: {error}", responseContent);
            throw new InvalidOperationException("No fue posible generar el número de expediente.");
        }

        var expedientes = JsonSerializer.Deserialize<List<ExpedienteExistenteDto>>(responseContent)
            ?? new List<ExpedienteExistenteDto>();

        var ultimoNumero = expedientes
            .Select(x => Regex.Match(x.NumeroExpediente ?? string.Empty, $@"^EXP-{year}-(\d+)$"))
            .Where(m => m.Success)
            .Select(m => int.Parse(m.Groups[1].Value))
            .DefaultIfEmpty(0)
            .Max();

        return $"EXP-{year}-{ultimoNumero + 1:D3}";
    }

    // ─── DTOs internos ───────────────────────────────────────────────

    public class CasoResponseDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("numero_expediente")]
        public string NumeroExpediente { get; set; } = string.Empty;

        [JsonPropertyName("nombre_ciudadano")]
        public string NombreCiudadano { get; set; } = string.Empty;

        [JsonPropertyName("documento_identidad")]
        public string DocumentoIdentidad { get; set; } = string.Empty;

        [JsonPropertyName("tipo_caso")]
        public string TipoCaso { get; set; } = string.Empty;

        [JsonPropertyName("descripcion")]
        public string Descripcion { get; set; } = string.Empty;

        [JsonPropertyName("fecha_registro")]
        public DateTime FechaRegistro { get; set; }

        [JsonPropertyName("estado")]
        public string Estado { get; set; } = "Abierto";
    }

    private sealed class ExpedienteExistenteDto
    {
        [JsonPropertyName("numero_expediente")]
        public string? NumeroExpediente { get; set; }
    }
}
