using System.Diagnostics;
using System.Net;
using System.Text.Json;
using ConsultaIntegradaDncd.Configuration;
using ConsultaIntegradaDncd.Models;

namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Consume UNA API externa con HttpClient y convierte su respuesta JSON en un
/// <see cref="ResultadoFuente"/>. Toda la lógica HTTP vive aquí, separada de la interfaz.
/// </summary>
public class ApiExternaService
{
    public const string NombreCliente = "ApiExterna";
    private static readonly JsonSerializerOptions JsonOpciones = new() { PropertyNameCaseInsensitive = true };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ApiExternaService> _logger;

    public ApiExternaService(IHttpClientFactory httpClientFactory, ILogger<ApiExternaService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// Consulta una fuente. La cédula puede venir con o sin guiones: se envía en el formato
    /// configurado para esa API. En modo "Automatico" se prueba primero sin guiones y, si la
    /// API no encuentra registros (o rechaza el formato con 400), se repite con guiones.
    /// </summary>
    public async Task<ResultadoFuente> ConsultarAsync(string clave, ApiExternaOptions api, string cedula,
                                                      CancellationToken ct = default)
    {
        var cronometro = Stopwatch.StartNew();
        var formatos = CedulaValidator.FormatosAProbar(cedula, api.FormatoCedula);
        ResultadoFuente resultado = null!;

        for (int i = 0; i < formatos.Count; i++)
        {
            resultado = await ConsultarConValorAsync(clave, api, formatos[i], ct);
            bool hayOtroFormato = i < formatos.Count - 1;
            bool probarOtro = resultado.Estado == EstadoConsulta.SinRegistros || resultado.CodigoHttp == 400;
            if (!hayOtroFormato || !probarOtro) break;
        }

        resultado.TiempoMs = cronometro.ElapsedMilliseconds;
        return resultado;
    }

    private async Task<ResultadoFuente> ConsultarConValorAsync(string clave, ApiExternaOptions api, string valor,
                                                              CancellationToken ct)
    {
        var resultado = new ResultadoFuente { Clave = clave, Nombre = api.Nombre, Grupo = api.Grupo };
        var cronometro = Stopwatch.StartNew();

        try
        {
            if (!api.EstaConfigurada)
                return Fallo(resultado, "La API no está configurada (URL / endpoint). Configúrela en la página \"Configuración de APIs\".");

            if (string.IsNullOrWhiteSpace(api.ApiKey))
                return Fallo(resultado, "No se ha configurado la API Key de esta fuente (página \"Configuración de APIs\").");

            // URL: {BaseUrl}{Endpoint}?cedula=00112345678
            var url = $"{api.BaseUrl.TrimEnd('/')}/{api.Endpoint.TrimStart('/')}" +
                      $"?{Uri.EscapeDataString(api.ParametroCedula)}={Uri.EscapeDataString(valor)}";

            var client = _httpClientFactory.CreateClient(NombreCliente);

            // Tiempo de espera de ESTA fuente (se puede cambiar en la configuración sin reiniciar)
            using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limite.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(api.TimeoutSegundos, 1, 120)));

            using var respuesta = await EnviarConReintentosAsync(client, url, api, limite.Token);
            resultado.CodigoHttp = (int)respuesta.StatusCode;
            var cuerpo = await respuesta.Content.ReadAsStringAsync(limite.Token);

            // ¿La respuesta la dio Cloudflare (u otro proxy) en vez de la API? (página HTML, no JSON)
            bool esProxy = respuesta.Headers.Server.ToString().Contains("cloudflare", StringComparison.OrdinalIgnoreCase)
                           && !cuerpo.TrimStart().StartsWith('{') && !cuerpo.TrimStart().StartsWith('[');

            return ProcesarRespuesta(resultado, respuesta.StatusCode, cuerpo, esProxy, api.HeaderApiKey);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Fallo(resultado, $"Tiempo de espera agotado ({api.TimeoutSegundos} s). La API no respondió.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Error de conexión con {Fuente}", api.Nombre);
            return Fallo(resultado, "Error de conexión: la API no está disponible o la URL es incorrecta.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error inesperado consultando {Fuente}", api.Nombre);
            return Fallo(resultado, $"Error inesperado: {ex.Message}");
        }
        finally
        {
            resultado.TiempoMs = cronometro.ElapsedMilliseconds;
        }
    }

    // ── Envío HTTP con la API Key en el encabezado y reintentos controlados ──
    private static async Task<HttpResponseMessage> EnviarConReintentosAsync(
        HttpClient client, string url, ApiExternaOptions api, CancellationToken ct)
    {
        for (int intento = 0; ; intento++)
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get, url);
            solicitud.Headers.Add(api.HeaderApiKey, api.ApiKey);   // ← API Key (X-API-Key)
            solicitud.Headers.Accept.ParseAdd("application/json");

            try
            {
                var respuesta = await client.SendAsync(solicitud, ct);
                bool transitorio = respuesta.StatusCode is HttpStatusCode.BadGateway
                                   or HttpStatusCode.ServiceUnavailable
                                   or HttpStatusCode.GatewayTimeout;

                if (!transitorio || intento >= api.Reintentos)
                    return respuesta;

                respuesta.Dispose();
            }
            catch (HttpRequestException) when (intento < api.Reintentos)
            {
                // Se reintenta después de una breve pausa
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500 * (intento + 1)), ct);
        }
    }

    // ── Procesamiento del código HTTP y del JSON recibido ──
    private static ResultadoFuente ProcesarRespuesta(ResultadoFuente r, HttpStatusCode codigo, string cuerpo,
                                                     bool esProxy = false, string header = "X-API-Key")
    {
        if (esProxy && (int)codigo >= 400)
            return Fallo(r, $"HTTP {(int)codigo} – Bloqueado por Cloudflare antes de llegar a la API del grupo " +
                            "(protección anti-bots). No es un problema de la clave: pidan al grupo que permita las " +
                            "peticiones de servidor a /api en Cloudflare (desactivar Bot Fight Mode o crear una regla de excepción).");

        RespuestaApi? json = null;
        bool jsonValido = true;
        try
        {
            json = LeerRespuesta(cuerpo);
        }
        catch (JsonException)
        {
            jsonValido = false;
        }

        switch (codigo)
        {
            case HttpStatusCode.BadRequest:
                return Fallo(r, $"HTTP 400 – Solicitud inválida. {json?.MensajeError}".Trim());
            case HttpStatusCode.Unauthorized:
                return Fallo(r, $"HTTP 401 – API Key incorrecta o ausente (encabezado usado: {header}). " +
                                $"{json?.MensajeError}".Trim());
            case HttpStatusCode.Forbidden:
                return Fallo(r, $"HTTP 403 – {json?.MensajeError ?? "La API Key no tiene permiso para esta consulta."}");
            case HttpStatusCode.NotFound:
                // 404 con JSON del contrato = la API confirmó que la cédula no existe.
                // 404 sin JSON = endpoint incorrecto (es un error, no "sin registros").
                if (json is not null)
                {
                    r.Estado = EstadoConsulta.SinRegistros;
                    r.Mensaje = "Cédula no encontrada en esta fuente (HTTP 404).";
                    return r;
                }
                return Fallo(r, "HTTP 404 – Endpoint no encontrado. Verifique la URL configurada.");
        }

        if ((int)codigo >= 500)
            return Fallo(r, $"HTTP {(int)codigo} – Error interno del servidor de la API. {json?.MensajeError}".Trim());

        if ((int)codigo is < 200 or >= 300)
            return Fallo(r, $"HTTP {(int)codigo} – Respuesta inesperada.");

        if (!jsonValido || json is null)
            return Fallo(r, "La API respondió, pero el JSON es inválido o no cumple el contrato acordado.");

        if (!json.Success)
            return Fallo(r, $"La API indicó success = false. {json.MensajeError}".Trim());

        r.Registros = (json.Data ?? new()).Select(ConvertirRegistro).ToList();
        r.Estado = r.Registros.Count > 0 ? EstadoConsulta.ConRegistros : EstadoConsulta.SinRegistros;
        r.Mensaje = r.Registros.Count > 0
            ? $"{r.Registros.Count} registro(s) encontrado(s)."
            : "La consulta fue exitosa, pero no existen registros para esta cédula.";
        return r;
    }

    // Nombres alternativos que algunas API usan en lugar de "data"
    private static readonly string[] CamposLista = { "data", "registros", "resultados", "items", "casos", "results" };

    /// <summary>
    /// Lee la respuesta aceptando:
    ///  · el contrato acordado: { "success": true, "cedula": "...", "totalRegistros": n, "data": [ ... ] }
    ///  · una lista directa: [ { ... }, { ... } ]  (se interpreta como éxito con esos registros)
    ///  · un objeto con la lista bajo otro nombre: "registros", "resultados", "items"…
    /// </summary>
    private static RespuestaApi? LeerRespuesta(string cuerpo)
    {
        if (string.IsNullOrWhiteSpace(cuerpo)) return null;

        using var doc = JsonDocument.Parse(cuerpo);
        var raiz = doc.RootElement;

        if (raiz.ValueKind == JsonValueKind.Array)
            return new RespuestaApi { Success = true, Data = LeerLista(raiz) };

        if (raiz.ValueKind != JsonValueKind.Object) throw new JsonException("Formato no reconocido.");

        var respuesta = JsonSerializer.Deserialize<RespuestaApi>(cuerpo, JsonOpciones)!;
        if (respuesta.Data is null)
        {
            foreach (var p in raiz.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.Array &&
                    CamposLista.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
                {
                    respuesta.Data = LeerLista(p.Value);
                    // Sin campo "success" pero con lista: se considera exitosa
                    if (!raiz.TryGetProperty("success", out _)) respuesta.Success = true;
                    break;
                }
            }
        }
        return respuesta;
    }

    private static List<Dictionary<string, JsonElement>> LeerLista(JsonElement lista) =>
        lista.EnumerateArray()
             .Where(e => e.ValueKind == JsonValueKind.Object)
             .Select(e => e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone()))
             .ToList();

    private static Dictionary<string, string> ConvertirRegistro(Dictionary<string, JsonElement> registro) =>
        registro.ToDictionary(p => p.Key, p => p.Value.ValueKind switch
        {
            JsonValueKind.String => p.Value.GetString() ?? string.Empty,
            JsonValueKind.Null or JsonValueKind.Undefined => "—",
            JsonValueKind.True => "Sí",
            JsonValueKind.False => "No",
            _ => p.Value.GetRawText()   // números, objetos y arreglos anidados
        });

    private static ResultadoFuente Fallo(ResultadoFuente r, string mensaje)
    {
        r.Estado = EstadoConsulta.Error;
        r.Mensaje = mensaje;
        r.Registros = new();
        return r;
    }
}
