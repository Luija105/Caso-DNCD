using System.Net;
using System.Text.Json;

namespace ConsultaIntegradaDncd.Services;

/// <summary>Resultado de un inicio de sesión contra Supabase Auth.</summary>
public record ResultadoLogin(bool Exito, string Mensaje, string? Email = null, string? Rol = null);

/// <summary>
/// Inicia sesión con un usuario de Supabase Auth (correo y contraseña) y lee su rol.
///
/// El rol se toma de <c>app_metadata.rol</c> del usuario. Ese campo solo lo puede modificar
/// el dueño del proyecto (panel de Supabase o SQL), a diferencia de <c>user_metadata</c>, que
/// cada usuario puede editar sobre sí mismo. Ver README, sección 4.0.
///
/// Usa la clave publishable de Supabase (pensada para ser pública); nunca la secret.
/// </summary>
public class SupabaseAuthService
{
    public const string NombreCliente = "SupabaseAuth";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SupabaseAuthService> _logger;

    public SupabaseAuthService(IHttpClientFactory httpClientFactory, IConfiguration configuration,
                               ILogger<SupabaseAuthService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    private string Url => (_configuration["Supabase:Url"] ?? string.Empty).TrimEnd('/');
    private string ClavePublica => _configuration["Supabase:PublishableKey"] ?? string.Empty;

    public bool EstaConfigurado =>
        Uri.TryCreate(Url, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(ClavePublica);

    public async Task<ResultadoLogin> IniciarSesionAsync(string email, string password)
    {
        if (!EstaConfigurado)
            return new(false, "Supabase no está configurado (Supabase:Url y Supabase:PublishableKey).");

        try
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"{Url}/auth/v1/token?grant_type=password")
            {
                Content = new StringContent(JsonSerializer.Serialize(new { email = email.Trim(), password }),
                                            System.Text.Encoding.UTF8, "application/json")
            };
            solicitud.Headers.Add("apikey", ClavePublica);

            using var respuesta = await _httpClientFactory.CreateClient(NombreCliente).SendAsync(solicitud);
            using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
            var raiz = json.RootElement;

            if (respuesta.IsSuccessStatusCode)
            {
                var usuario = raiz.GetProperty("user");
                var correo = usuario.TryGetProperty("email", out var e) ? e.GetString() : email;
                string? rol = null;
                if (usuario.TryGetProperty("app_metadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
                {
                    if (meta.TryGetProperty("rol", out var r) && r.ValueKind == JsonValueKind.String) rol = r.GetString();
                    else if (meta.TryGetProperty("role", out r) && r.ValueKind == JsonValueKind.String) rol = r.GetString();
                }
                return new(true, "Sesión iniciada.", correo, rol);
            }

            var codigo = raiz.TryGetProperty("error_code", out var c) ? c.GetString() : null;
            return respuesta.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => new(false, "Demasiados intentos. Espere unos minutos e intente de nuevo."),
                _ when codigo == "email_not_confirmed" => new(false, "El correo de este usuario no está confirmado en Supabase."),
                _ when codigo == "invalid_credentials" || respuesta.StatusCode == HttpStatusCode.BadRequest
                    => new(false, "Correo o contraseña incorrectos."),
                _ => new(false, $"Supabase respondió HTTP {(int)respuesta.StatusCode}.")
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "No se pudo contactar a Supabase Auth.");
            return new(false, "No se pudo conectar con Supabase. Intente de nuevo.");
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Respuesta inesperada de Supabase Auth.");
            return new(false, "Supabase devolvió una respuesta inesperada.");
        }
    }
}
