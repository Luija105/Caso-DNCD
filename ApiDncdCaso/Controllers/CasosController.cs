using Microsoft.AspNetCore.Mvc;
using ApiDncdCaso.Models;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// API de casos y expedientes DNCD (Grupo D).
///
///   GET    /api/casos?cedula=00100000001      → casos de una cédula (o de un expediente)
///   GET    /api/casos/siguiente-expediente    → número que tendrá el próximo caso
///   POST   /api/casos                         → crea un caso (expediente secuencial)       [escritura]
///   PATCH  /api/casos/{id}/estado             → cambia el estado (Abierto/En proceso/Cerrado) [escritura]
///   DELETE /api/casos/{id}                    → elimina un caso                            [escritura]
///
/// Todas requieren el encabezado X-API-Key. Las operaciones de escritura solo las pueden
/// usar los clientes listados en "ClientesConEscritura" (por defecto, nuestro GrupoD);
/// los demás grupos reciben 403.
/// </summary>
[Produces("application/json")]
[Route("api/[controller]")]
[ApiController]
public class CasosController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOpciones = new() { PropertyNameCaseInsensitive = true };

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

    // ─────────────────────────────────────────────────────────────────
    // GET /api/casos?cedula=00100000001
    // Devuelve TODOS los casos de una cédula (o el de un expediente),
    // ordenados del más antiguo al más reciente, con el contrato estándar.
    // La cédula se acepta con o sin guiones (001-0000000-1 / 00100000001).
    // ─────────────────────────────────────────────────────────────────
    /// <summary>Consulta todos los casos de una cédula (o el de un número de expediente).</summary>
    /// <remarks>
    /// La cédula se acepta en cualquier formato: `00112345678`, `001-1234567-8`, `001 1234567 8`.
    /// También acepta un expediente: `EXP-2026-001`. Si la persona tiene varios casos, se devuelven todos.
    ///
    /// Ejemplo: `GET /api/casos?cedula=00112345678`
    /// </remarks>
    /// <param name="cedula">Cédula de 11 dígitos (con o sin guiones) o número de expediente.</param>
    /// <param name="documento">Alternativa a <c>cedula</c> (mismo uso).</param>
    /// <response code="200">Consulta exitosa (con o sin registros: ver <c>totalRegistros</c>).</response>
    /// <response code="400">Falta la cédula o el formato es inválido.</response>
    /// <response code="401">API Key ausente o incorrecta.</response>
    /// <response code="502">La base de datos no respondió correctamente.</response>
    /// <response code="504">Tiempo de espera agotado con la base de datos.</response>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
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
        bool esCedula = EsCedula(parametro);
        bool esExpediente = Regex.IsMatch(parametro, @"^EXP-\d{4}-\d+$", RegexOptions.IgnoreCase);

        if (esCedula)
        {
            valores.Add(SoloDigitos(parametro));
            valores.Add(CedulaConGuiones(parametro));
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

        string cedulaRespuesta = esCedula ? SoloDigitos(parametro) : parametro.ToUpperInvariant();

        try
        {
            using var client = CrearClienteSupabase(out var supabaseUrl);
            if (client is null)
                return StatusCode(500, RespuestaError(cedulaRespuesta, "Configuración de Supabase incompleta."));

            var lista = Uri.EscapeDataString(string.Join(",", valores.Select(v => $"\"{v}\"")));
            string url = $"{supabaseUrl}/rest/v1/casos_dncd?select=*" +
                         $"&or=(numero_expediente.in.({lista}),documento_identidad.in.({lista}))" +
                         "&order=id.asc";

            var response = await client.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("Error en Supabase: {error}", errorContent);
                return StatusCode(502, RespuestaError(cedulaRespuesta, "Error al consultar la base de datos."));
            }

            var registros = await LeerCasosAsync(response);

            // Respuesta en contrato estándar (sección 8 del documento)
            return Ok(new
            {
                success = true,
                cedula = cedulaRespuesta,
                totalRegistros = registros.Count,
                data = registros.Select(Mapear)
            });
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
    // GET /api/casos/siguiente-expediente
    // Muestra qué número de expediente recibirá el próximo caso.
    // (Es solo una vista previa: el número definitivo se asigna al crear.)
    // ─────────────────────────────────────────────────────────────────
    /// <summary>Número de expediente que recibirá el próximo caso (vista previa).</summary>
    /// <remarks>El número definitivo se asigna al crear el caso con POST.</remarks>
    /// <response code="200">Ejemplo: <c>{ "success": true, "numeroExpediente": "EXP-2026-013" }</c></response>
    /// <response code="401">API Key ausente o incorrecta.</response>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [HttpGet("siguiente-expediente")]
    public async Task<IActionResult> SiguienteExpediente()
    {
        using var client = CrearClienteSupabase(out var supabaseUrl);
        if (client is null)
            return StatusCode(500, new { success = false, error = "Configuración de Supabase incompleta." });

        try
        {
            var numero = await GenerarNumeroExpedienteAsync(client, supabaseUrl);
            return Ok(new { success = true, numeroExpediente = numero });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo calcular el siguiente expediente.");
            return StatusCode(502, new { success = false, error = "No fue posible calcular el siguiente expediente." });
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // POST /api/casos
    // Crea un caso nuevo. El número de expediente sigue la secuencia de la
    // base de datos: toma el mayor EXP-{año}-NNN existente y le suma 1.
    // La cédula se guarda siempre con el formato 000-0000000-0.
    // ─────────────────────────────────────────────────────────────────
    /// <summary>Crea un caso. La API asigna el número de expediente siguiente (EXP-AAAA-NNN).</summary>
    /// <remarks>
    /// **Solo Grupo D** (otros grupos reciben 403). No envíe el número de expediente: se calcula a partir del
    /// mayor existente del año (EXP-2026-012 → EXP-2026-013). La cédula se guarda como `000-0000000-0`.
    ///
    ///     {
    ///       "nombre_ciudadano": "Juan Pérez",
    ///       "documento_identidad": "00112345678",
    ///       "tipo_caso": "Investigación de Sustancias",
    ///       "descripcion": "Descripción del caso"
    ///     }
    /// </remarks>
    /// <response code="201">Caso creado; devuelve el expediente asignado.</response>
    /// <response code="400">Datos inválidos (lista de errores en <c>errores</c>).</response>
    /// <response code="401">API Key ausente o incorrecta.</response>
    /// <response code="403">La API Key solo tiene permiso de consulta.</response>
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CasoDto caso)
    {
        if (!PuedeEscribir(out var prohibido)) return prohibido!;

        // Normalización de los datos recibidos
        caso.NombreCiudadano = caso.NombreCiudadano.Trim();
        caso.DocumentoIdentidad = CedulaConGuiones(caso.DocumentoIdentidad);
        caso.TipoCaso = caso.TipoCaso.Trim();
        caso.Descripcion = caso.Descripcion.Trim();

        using var client = CrearClienteSupabase(out var supabaseUrl);
        if (client is null)
            return StatusCode(500, new { success = false, error = "Configuración de Supabase incompleta." });

        client.DefaultRequestHeaders.Add("Prefer", "return=representation");

        try
        {
            // Si dos personas crean un caso al mismo tiempo, ambos podrían calcular el mismo
            // número; si la base de datos lo rechaza por duplicado (409) se recalcula y reintenta.
            for (int intento = 1; intento <= 3; intento++)
            {
                caso.NumeroExpediente = await GenerarNumeroExpedienteAsync(client, supabaseUrl);

                using var content = new StringContent(JsonSerializer.Serialize(caso), Encoding.UTF8, "application/json");
                var response = await client.PostAsync($"{supabaseUrl}/rest/v1/casos_dncd", content);

                if (response.StatusCode == HttpStatusCode.Conflict && intento < 3)
                {
                    _logger.LogWarning("Expediente {numero} duplicado; reintentando.", caso.NumeroExpediente);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    _logger.LogError("Error al crear caso en Supabase: {error}", error);
                    return StatusCode(502, new { success = false, error = "La base de datos rechazó el caso." });
                }

                var creado = (await LeerCasosAsync(response)).FirstOrDefault();
                _logger.LogInformation("Caso {numero} creado por {cliente}.", caso.NumeroExpediente, ClienteActual);

                return Created($"/api/casos?cedula={Uri.EscapeDataString(caso.NumeroExpediente)}", new
                {
                    success = true,
                    message = $"Caso {caso.NumeroExpediente} creado exitosamente.",
                    numeroExpediente = caso.NumeroExpediente,
                    data = creado is null ? null : Mapear(creado)
                });
            }

            return StatusCode(409, new { success = false, error = "No fue posible asignar un número de expediente. Intente de nuevo." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción al crear caso.");
            return StatusCode(500, new { success = false, error = "Error interno al crear el caso." });
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // PATCH /api/casos/{id}/estado   { "estado": "Cerrado" }
    // Cambia el estado de un caso: Abierto, En proceso o Cerrado.
    // ─────────────────────────────────────────────────────────────────
    /// <summary>Cambia el estado de un caso: Abierto, En proceso o Cerrado.</summary>
    /// <remarks>**Solo Grupo D.** Cuerpo: <c>{ "estado": "Cerrado" }</c></remarks>
    /// <param name="id">ID interno del caso (campo <c>id</c> de la consulta).</param>
    /// <param name="cambio">Nuevo estado.</param>
    /// <response code="200">Estado actualizado.</response>
    /// <response code="400">Estado no permitido.</response>
    /// <response code="403">La API Key solo tiene permiso de consulta.</response>
    /// <response code="404">No existe un caso con ese ID.</response>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [HttpPatch("{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambioEstadoDto cambio)
    {
        if (!PuedeEscribir(out var prohibido)) return prohibido!;

        var estado = CambioEstadoDto.EstadosValidos
            .FirstOrDefault(e => string.Equals(e, cambio.Estado.Trim(), StringComparison.OrdinalIgnoreCase));
        if (estado is null)
            return BadRequest(new
            {
                success = false,
                error = $"Estado inválido. Valores permitidos: {string.Join(", ", CambioEstadoDto.EstadosValidos)}."
            });

        using var client = CrearClienteSupabase(out var supabaseUrl);
        if (client is null)
            return StatusCode(500, new { success = false, error = "Configuración de Supabase incompleta." });

        try
        {
            client.DefaultRequestHeaders.Add("Prefer", "return=representation");
            using var content = new StringContent(JsonSerializer.Serialize(new { estado }), Encoding.UTF8, "application/json");
            var response = await client.PatchAsync($"{supabaseUrl}/rest/v1/casos_dncd?id=eq.{id}", content);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Error al cambiar estado del caso {id}: {error}", id, await response.Content.ReadAsStringAsync());
                return StatusCode(502, new { success = false, error = "La base de datos rechazó el cambio." });
            }

            var actualizado = (await LeerCasosAsync(response)).FirstOrDefault();
            if (actualizado is null)
                return await RespuestaSinFilasAsync(client, supabaseUrl, id, "actualizar (UPDATE)");

            _logger.LogInformation("Caso {id} → {estado} por {cliente}.", id, estado, ClienteActual);
            return Ok(new
            {
                success = true,
                message = $"El caso {actualizado.NumeroExpediente} ahora está \"{estado}\".",
                data = Mapear(actualizado)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción al cambiar estado del caso {id}.", id);
            return StatusCode(500, new { success = false, error = "Error interno al cambiar el estado." });
        }
    }

    // ─────────────────────────────────────────────────────────────────
    // DELETE /api/casos/{id}
    // Elimina un caso por su ID.
    // ─────────────────────────────────────────────────────────────────
    /// <summary>Elimina un caso por su ID.</summary>
    /// <remarks>**Solo Grupo D.** No se puede deshacer.</remarks>
    /// <param name="id">ID interno del caso (campo <c>id</c> de la consulta).</param>
    /// <response code="200">Caso eliminado.</response>
    /// <response code="403">La API Key solo tiene permiso de consulta.</response>
    /// <response code="404">No existe un caso con ese ID.</response>
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!PuedeEscribir(out var prohibido)) return prohibido!;

        using var client = CrearClienteSupabase(out var supabaseUrl);
        if (client is null)
            return StatusCode(500, new { success = false, error = "Configuración de Supabase incompleta." });

        try
        {
            client.DefaultRequestHeaders.Add("Prefer", "return=representation");

            var response = await client.DeleteAsync($"{supabaseUrl}/rest/v1/casos_dncd?id=eq.{id}");

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Error al eliminar caso {id}: {error}", id, await response.Content.ReadAsStringAsync());
                return StatusCode(502, new { success = false, error = "La base de datos rechazó la eliminación." });
            }

            var eliminado = (await LeerCasosAsync(response)).FirstOrDefault();
            if (eliminado is null)
                return await RespuestaSinFilasAsync(client, supabaseUrl, id, "eliminar (DELETE)");

            _logger.LogInformation("Caso {numero} (ID {id}) eliminado por {cliente}.", eliminado.NumeroExpediente, id, ClienteActual);
            return Ok(new
            {
                success = true,
                message = $"Caso {eliminado.NumeroExpediente} eliminado exitosamente."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Excepción al eliminar caso {id}.", id);
            return StatusCode(500, new { success = false, error = "Error interno al eliminar el caso." });
        }
    }

    // ─── Ayudantes ───────────────────────────────────────────────────

    /// <summary>Nombre del grupo dueño de la API Key (lo pone el middleware de Program.cs).</summary>
    private string ClienteActual => HttpContext.Items["ClienteApi"] as string ?? "desconocido";

    /// <summary>Solo los clientes de "ClientesConEscritura" pueden crear, modificar o eliminar.</summary>
    private bool PuedeEscribir(out IActionResult? prohibido)
    {
        var permitidos = _configuration.GetSection("ClientesConEscritura").Get<string[]>() ?? new[] { "GrupoD" };
        if (permitidos.Contains(ClienteActual, StringComparer.OrdinalIgnoreCase))
        {
            prohibido = null;
            return true;
        }

        _logger.LogWarning("{cliente} intentó una operación de escritura sin permiso.", ClienteActual);
        prohibido = StatusCode(StatusCodes.Status403Forbidden, new
        {
            success = false,
            error = "Esta API Key solo tiene permiso de consulta."
        });
        return false;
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

    // Supabase responde [] tanto si el ID no existe como si una política de seguridad (RLS)
    // no permite la operación. Se distingue consultando si la fila existe.
    private async Task<IActionResult> RespuestaSinFilasAsync(HttpClient client, string supabaseUrl, int id, string operacion)
    {
        var consulta = await client.GetAsync($"{supabaseUrl}/rest/v1/casos_dncd?select=id&id=eq.{id}");
        bool existe = consulta.IsSuccessStatusCode && (await LeerCasosAsync(consulta)).Count > 0;
        if (!existe)
            return NotFound(new { success = false, error = $"No se encontró ningún caso con ID {id}." });

        _logger.LogError("Supabase no permite {operacion} en casos_dncd (revisar políticas RLS).", operacion);
        return StatusCode(502, new
        {
            success = false,
            error = $"La base de datos no permite {operacion} casos. Hay que agregar la política en Supabase (ver README)."
        });
    }

    private static async Task<List<CasoBdDto>> LeerCasosAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        return string.IsNullOrWhiteSpace(json)
            ? new List<CasoBdDto>()
            : JsonSerializer.Deserialize<List<CasoBdDto>>(json, JsonOpciones) ?? new List<CasoBdDto>();
    }

    // Registro de la base de datos → formato que devuelve la API (camelCase)
    private static object Mapear(CasoBdDto r) => new
    {
        id = r.Id,
        numeroExpediente = r.NumeroExpediente,
        nombreCiudadano = r.NombreCiudadano,
        documentoIdentidad = r.DocumentoIdentidad,
        tipoCaso = r.TipoCaso,
        descripcion = r.Descripcion,
        fecha = r.FechaRegistro.ToString("yyyy-MM-dd"),
        estado = r.Estado
    };

    private static object RespuestaError(string cedula, string error) => new
    {
        success = false,
        cedula,
        totalRegistros = 0,
        error,
        data = Array.Empty<object>()
    };

    // 11 dígitos con separadores opcionales: 00112345678, 001-1234567-8, 001 1234567 8, 001.1234567.8
    private static bool EsCedula(string valor) => Regex.IsMatch(valor, @"^[\s.\-]*(\d[\s.\-]*){11}$");

    private static string SoloDigitos(string valor) => new(valor.Where(char.IsDigit).ToArray());

    private static string CedulaConGuiones(string valor)
    {
        var d = SoloDigitos(valor);
        return d.Length == 11 ? $"{d[..3]}-{d.Substring(3, 7)}-{d[10..]}" : valor.Trim();
    }

    // ─────────────────────────────────────────────────────────────────
    // Calcula el siguiente número de expediente: EXP-{año}-NNN
    // Busca el mayor número del año actual en la base de datos y le suma 1
    // (EXP-2026-012 → EXP-2026-013). Al cambiar de año empieza en 001.
    // ─────────────────────────────────────────────────────────────────
    private async Task<string> GenerarNumeroExpedienteAsync(HttpClient client, string supabaseUrl)
    {
        var year = DateTime.Now.Year;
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

    /// <summary>Fila de la tabla casos_dncd tal como la devuelve Supabase.</summary>
    private sealed class CasoBdDto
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
