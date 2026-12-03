using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConsultaIntegradaDncd.Models;

namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Cliente de NUESTRA API (Grupo D) para gestionar casos: buscar, crear con expediente
/// secuencial, cambiar estado y eliminar. Usa la sección "ApiDncd" de la configuración:
/// BaseUrl en appsettings.json y la ApiKey (la de GrupoD) en user-secrets.
/// </summary>
public class DncdCasosService
{
    public const string NombreCliente = "ApiDncd";
    private static readonly JsonSerializerOptions JsonOpciones = new() { PropertyNameCaseInsensitive = true };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DncdCasosService> _logger;
    private readonly AdminSesionService _sesion;

    public DncdCasosService(IHttpClientFactory httpClientFactory, IConfiguration configuration,
                            ILogger<DncdCasosService> logger, AdminSesionService sesion)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
        _sesion = sesion;
    }

    private const string MensajeSinSesion = "Debe iniciar sesión para registrar, modificar o eliminar casos.";

    private string BaseUrl => (_configuration["ApiDncd:BaseUrl"] ?? string.Empty).TrimEnd('/');
    private string ApiKey => _configuration["ApiDncd:ApiKey"] ?? string.Empty;

    public bool EstaConfigurada =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>GET /api/casos?cedula= → todos los casos de una cédula (o un expediente).</summary>
    public Task<ResultadoOperacion<List<CasoDncd>>> BuscarAsync(string cedulaOExpediente) =>
        EnviarAsync<List<CasoDncd>>(HttpMethod.Get,
            $"/api/casos?cedula={Uri.EscapeDataString(cedulaOExpediente.Trim())}", null,
            async r => (await r.Content.ReadFromJsonAsync<RespuestaLista>(JsonOpciones))?.Data ?? new());

    /// <summary>GET /api/casos/siguiente-expediente → vista previa del próximo número.</summary>
    public Task<ResultadoOperacion<string>> SiguienteExpedienteAsync() =>
        EnviarAsync<string>(HttpMethod.Get, "/api/casos/siguiente-expediente", null,
            async r => (await r.Content.ReadFromJsonAsync<RespuestaCreacion>(JsonOpciones))?.NumeroExpediente);

    /// <summary>POST /api/casos → crea el caso; la API asigna el número de expediente.</summary>
    public Task<ResultadoOperacion<CasoDncd>> CrearAsync(NuevoCasoForm caso) =>
        !_sesion.Autenticado ? Task.FromResult(ResultadoOperacion<CasoDncd>.Fallo(MensajeSinSesion)) :
        EnviarAsync<CasoDncd>(HttpMethod.Post, "/api/casos", caso,
            async r => (await r.Content.ReadFromJsonAsync<RespuestaCreacion>(JsonOpciones))?.Data);

    /// <summary>PATCH /api/casos/{id}/estado → Abierto, En proceso o Cerrado.</summary>
    public Task<ResultadoOperacion<CasoDncd>> CambiarEstadoAsync(int id, string estado) =>
        !_sesion.Autenticado ? Task.FromResult(ResultadoOperacion<CasoDncd>.Fallo(MensajeSinSesion)) :
        EnviarAsync<CasoDncd>(HttpMethod.Patch, $"/api/casos/{id}/estado", new { estado },
            async r => (await r.Content.ReadFromJsonAsync<RespuestaCreacion>(JsonOpciones))?.Data);

    /// <summary>DELETE /api/casos/{id}.</summary>
    public Task<ResultadoOperacion<bool>> EliminarAsync(int id) =>
        !_sesion.Autenticado ? Task.FromResult(ResultadoOperacion<bool>.Fallo(MensajeSinSesion)) :
        EnviarAsync<bool>(HttpMethod.Delete, $"/api/casos/{id}", null, _ => Task.FromResult(true));

    // ── Envío común: X-API-Key, manejo de códigos HTTP y excepciones ──
    private async Task<ResultadoOperacion<T>> EnviarAsync<T>(HttpMethod metodo, string ruta, object? cuerpo,
                                                            Func<HttpResponseMessage, Task<T?>> leer)
    {
        if (!EstaConfigurada)
            return ResultadoOperacion<T>.Fallo(
                "La API DNCD no está configurada (ApiDncd:BaseUrl en appsettings.json y ApiDncd:ApiKey en user-secrets).");

        try
        {
            using var solicitud = new HttpRequestMessage(metodo, BaseUrl + ruta);
            solicitud.Headers.Add("X-API-Key", ApiKey);
            if (cuerpo is not null)
                solicitud.Content = JsonContent.Create(cuerpo);

            var client = _httpClientFactory.CreateClient(NombreCliente);
            using var respuesta = await client.SendAsync(solicitud);
            int codigo = (int)respuesta.StatusCode;

            if (respuesta.IsSuccessStatusCode)
            {
                var mensaje = await LeerMensajeAsync(respuesta, "message");
                return ResultadoOperacion<T>.Ok(await leer(respuesta), mensaje ?? string.Empty, codigo);
            }

            var error = await LeerMensajeAsync(respuesta, "error");
            return respuesta.StatusCode switch
            {
                HttpStatusCode.Unauthorized => ResultadoOperacion<T>.Fallo("HTTP 401 – API Key incorrecta o ausente.", codigo),
                HttpStatusCode.Forbidden => ResultadoOperacion<T>.Fallo("HTTP 403 – Esta API Key solo tiene permiso de consulta.", codigo),
                _ => ResultadoOperacion<T>.Fallo($"HTTP {codigo} – {error ?? "Error de la API."}", codigo)
            };
        }
        catch (TaskCanceledException)
        {
            return ResultadoOperacion<T>.Fallo("Tiempo de espera agotado. La API no respondió.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Error de conexión con la API DNCD");
            return ResultadoOperacion<T>.Fallo("Error de conexión: la API DNCD no está disponible.");
        }
        catch (JsonException)
        {
            return ResultadoOperacion<T>.Fallo("La API respondió con un JSON inválido.");
        }
    }

    // Lee un campo de texto ("message" o "error") del cuerpo JSON sin consumirlo para la lectura principal.
    private static async Task<string?> LeerMensajeAsync(HttpResponseMessage respuesta, string campo)
    {
        try
        {
            await respuesta.Content.LoadIntoBufferAsync();
            var json = await respuesta.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String
                ? valor.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class RespuestaLista
    {
        [JsonPropertyName("data")] public List<CasoDncd>? Data { get; set; }
    }

    private sealed class RespuestaCreacion
    {
        [JsonPropertyName("numeroExpediente")] public string? NumeroExpediente { get; set; }
        [JsonPropertyName("data")] public CasoDncd? Data { get; set; }
    }
}
