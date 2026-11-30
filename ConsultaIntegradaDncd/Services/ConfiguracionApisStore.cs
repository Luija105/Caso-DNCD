using System.Text.Json;
using ConsultaIntegradaDncd.Configuration;

namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Guarda en el servidor la configuración de las API externas que se edita desde la página
/// "Configuración de APIs" (URL, endpoint, API Key…).
///
/// Se escribe en {Datos:Directorio}/apis-externas.json (por defecto la carpeta App_Data del
/// proyecto). Ese archivo se carga como fuente de configuración con prioridad sobre
/// appsettings.json, user-secrets y variables de entorno, así que lo guardado desde la página
/// se mantiene al reiniciar o al hospedar la aplicación. NO se sube a GitHub (.gitignore).
/// </summary>
public class ConfiguracionApisStore
{
    public const string NombreArchivo = "apis-externas.json";
    private static readonly JsonSerializerOptions JsonOpciones = new() { WriteIndented = true };
    private static readonly SemaphoreSlim Candado = new(1, 1);

    private readonly IConfiguration _configuration;
    private readonly ILogger<ConfiguracionApisStore> _logger;

    public ConfiguracionApisStore(IConfiguration configuration, ILogger<ConfiguracionApisStore> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>Carpeta donde se guardan los datos (se crea al iniciar en Program.cs).</summary>
    public static string ObtenerDirectorio(IConfiguration configuration, string contentRoot)
    {
        var dir = configuration["Datos:Directorio"];
        return string.IsNullOrWhiteSpace(dir) ? Path.Combine(contentRoot, "App_Data") : dir;
    }

    public string RutaArchivo { get; private set; } = string.Empty;

    public void Inicializar(string directorio) => RutaArchivo = Path.Combine(directorio, NombreArchivo);

    /// <summary>Guarda todas las fuentes y recarga la configuración para que se apliquen al instante.</summary>
    public async Task GuardarAsync(IReadOnlyDictionary<string, ApiExternaOptions> fuentes)
    {
        var contenido = new Dictionary<string, object>
        {
            [ApisExternasOptions.Seccion] = fuentes.ToDictionary(f => f.Key, f => new
            {
                f.Value.Nombre,
                f.Value.Grupo,
                f.Value.Activa,
                BaseUrl = f.Value.BaseUrl.Trim(),
                Endpoint = f.Value.Endpoint.Trim(),
                ParametroCedula = f.Value.ParametroCedula.Trim(),
                f.Value.FormatoCedula,
                HeaderApiKey = f.Value.HeaderApiKey.Trim(),
                ApiKey = f.Value.ApiKey.Trim(),
                f.Value.TimeoutSegundos,
                f.Value.Reintentos
            })
        };

        await Candado.WaitAsync();
        try
        {
            // Escritura atómica: primero a un temporal y luego se reemplaza el archivo.
            var temporal = RutaArchivo + ".tmp";
            await File.WriteAllTextAsync(temporal, JsonSerializer.Serialize(contenido, JsonOpciones));
            File.Move(temporal, RutaArchivo, overwrite: true);
        }
        finally
        {
            Candado.Release();
        }

        // Aplica los cambios de inmediato (sin esperar al vigilante de archivos)
        (_configuration as IConfigurationRoot)?.Reload();
        _logger.LogInformation("Configuración de API externas guardada en {Ruta}.", RutaArchivo);
    }

    public bool ExisteArchivo => File.Exists(RutaArchivo);
}
