using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Copia de la configuración de APIs en una tabla de Supabase, para que no se pierda en
/// hostings que borran los archivos al reiniciar o redesplegar (como el plan gratis de Render).
///
/// Tabla <c>public.configuracion_app (clave text primary key, valor jsonb, actualizado timestamptz)</c>
/// con RLS activado y SIN políticas: solo la clave secret (que vive en el servidor) puede leerla.
/// Se activa al definir Supabase:SecretKey (variable de entorno Supabase__SecretKey).
/// </summary>
public static class ConfiguracionRemotaSupabase
{
    public const string Tabla = "configuracion_app";
    public const string ClaveFila = "apis-externas";

    public static bool EstaConfigurada(IConfiguration c) =>
        Uri.TryCreate(c["Supabase:Url"], UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(c["Supabase:SecretKey"]);

    private static HttpClient CrearCliente(IConfiguration c)
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var clave = c["Supabase:SecretKey"]!;
        client.DefaultRequestHeaders.Add("apikey", clave);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", clave);
        return client;
    }

    private static string Base(IConfiguration c) => $"{c["Supabase:Url"]!.TrimEnd('/')}/rest/v1/{Tabla}";

    /// <summary>Descarga la configuración guardada (JSON) o null si no hay ninguna.</summary>
    public static async Task<string?> DescargarAsync(IConfiguration c)
    {
        using var client = CrearCliente(c);
        using var r = await client.GetAsync($"{Base(c)}?select=valor&clave=eq.{ClaveFila}");
        var cuerpo = await r.Content.ReadAsStringAsync();
        if (!r.IsSuccessStatusCode)
            throw new InvalidOperationException($"Supabase respondió HTTP {(int)r.StatusCode}: {cuerpo}");

        var filas = JsonNode.Parse(cuerpo)?.AsArray();
        var valor = filas is { Count: > 0 } ? filas[0]?["valor"] : null;
        return valor?.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Guarda (inserta o reemplaza) la configuración en Supabase.</summary>
    public static async Task SubirAsync(IConfiguration c, string json)
    {
        using var client = CrearCliente(c);
        client.DefaultRequestHeaders.Add("Prefer", "resolution=merge-duplicates,return=minimal");
        var fila = new JsonObject
        {
            ["clave"] = ClaveFila,
            ["valor"] = JsonNode.Parse(json),
            ["actualizado"] = DateTime.UtcNow.ToString("o")
        };
        using var contenido = new StringContent(fila.ToJsonString(), Encoding.UTF8, "application/json");
        using var r = await client.PostAsync($"{Base(c)}?on_conflict=clave", contenido);
        if (!r.IsSuccessStatusCode)
            throw new InvalidOperationException($"Supabase respondió HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
    }
}
