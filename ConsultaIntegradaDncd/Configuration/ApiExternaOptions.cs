namespace ConsultaIntegradaDncd.Configuration;

/// <summary>
/// Configuración de una API externa (sección "ApisExternas" de appsettings.json).
/// La ApiKey NO se escribe en appsettings.json: se carga desde user-secrets
/// (desarrollo) o variables de entorno (servidor). Ver README.md.
/// </summary>
public class ApiExternaOptions
{
    /// <summary>Nombre visible de la fuente (ej. "Datos bancarios").</summary>
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Grupo que desarrolló la API (A, B o C).</summary>
    public string Grupo { get; set; } = string.Empty;

    /// <summary>URL base pública con HTTPS (ej. https://api-grupo-a.com).</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Endpoint de consulta por cédula (ej. /api/clientes).</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>Nombre del parámetro de consulta (normalmente "cedula").</summary>
    public string ParametroCedula { get; set; } = "cedula";

    /// <summary>
    /// Cómo se envía la cédula: "Automatico" (prueba 00100000001 y, si no hay registros,
    /// 001-0000000-1), "SinGuiones" o "ConGuiones".
    /// </summary>
    public string FormatoCedula { get; set; } = "Automatico";

    /// <summary>Nombre del encabezado HTTP que transporta la clave.</summary>
    public string HeaderApiKey { get; set; } = "X-API-Key";

    /// <summary>Clave proporcionada por el grupo dueño de la API (desde user-secrets).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Tiempo máximo de espera por solicitud.</summary>
    public int TimeoutSegundos { get; set; } = 10;

    /// <summary>Reintentos ante fallos transitorios (conexión, 502, 503, 504).</summary>
    public int Reintentos { get; set; } = 1;

    /// <summary>Si es false, la fuente no se consulta (útil durante las pruebas).</summary>
    public bool Activa { get; set; } = true;

    public bool EstaConfigurada =>
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        !string.IsNullOrWhiteSpace(Endpoint);

    public ApiExternaOptions Clonar() => (ApiExternaOptions)MemberwiseClone();
}

/// <summary>
/// Raíz de la sección "ApisExternas": clave de la fuente → configuración.
/// Claves esperadas: "Bancaria" (Grupo A), "Policial" (Grupo B), "Judicial" (Grupo C).
/// </summary>
public class ApisExternasOptions : Dictionary<string, ApiExternaOptions>
{
    public const string Seccion = "ApisExternas";
}
