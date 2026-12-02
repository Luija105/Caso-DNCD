using System.Diagnostics;
using ConsultaIntegradaDncd.Configuration;
using ConsultaIntegradaDncd.Models;
using Microsoft.Extensions.Options;

namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Consulta centralizada: lanza las solicitudes a las tres API externas de forma
/// concurrente con Task.WhenAll y arma el resumen general.
/// Si una API falla, las demás continúan (cada consulta captura sus propios errores).
/// </summary>
public class ConsultaIntegradaService
{
    /// <summary>Clave de la fuente propia (nuestra API del Grupo D).</summary>
    public const string ClaveFuentePropia = "Dncd";

    private readonly ApiExternaService _apiExterna;
    private readonly IOptionsMonitor<ApisExternasOptions> _opciones;
    private readonly IConfiguration _configuration;

    public ConsultaIntegradaService(ApiExternaService apiExterna, IOptionsMonitor<ApisExternasOptions> opciones,
                                    IConfiguration configuration)
    {
        _apiExterna = apiExterna;
        _opciones = opciones;
        _configuration = configuration;
    }

    /// <summary>Las API de los otros grupos (A, B, C), ordenadas por grupo.</summary>
    public IReadOnlyList<KeyValuePair<string, ApiExternaOptions>> TodasLasFuentes =>
        _opciones.CurrentValue.OrderBy(f => f.Value.Grupo).ThenBy(f => f.Key).ToList();

    /// <summary>
    /// Fuentes que se consultan: las API activas de los otros grupos y, al final, nuestra
    /// propia API (Grupo D) para comparar los resultados.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, ApiExternaOptions>> Fuentes
    {
        get
        {
            var fuentes = TodasLasFuentes.Where(f => f.Value.Activa).ToList();
            if (FuentePropia() is { } propia) fuentes.Add(propia);
            return fuentes;
        }
    }

    /// <summary>
    /// Nuestra API como fuente de la consulta. Usa la misma conexión que "Gestión de casos"
    /// (ApiDncd:BaseUrl y ApiDncd:ApiKey). Se puede ocultar con ApiDncd:MostrarEnConsulta = false.
    /// </summary>
    private KeyValuePair<string, ApiExternaOptions>? FuentePropia()
    {
        if (!_configuration.GetValue("ApiDncd:MostrarEnConsulta", true)) return null;

        var api = new ApiExternaOptions
        {
            Nombre = "Casos DNCD (nuestra API)",
            Grupo = "D",
            BaseUrl = _configuration["ApiDncd:BaseUrl"] ?? string.Empty,
            Endpoint = "/api/casos",
            ParametroCedula = "cedula",
            FormatoCedula = "SinGuiones",       // nuestra API acepta cualquier formato
            HeaderApiKey = "X-API-Key",
            ApiKey = _configuration["ApiDncd:ApiKey"] ?? string.Empty,
            TimeoutSegundos = _configuration.GetValue<int?>("ApiDncd:TimeoutSegundos") ?? 10,
            Reintentos = 1,
            Activa = true
        };
        return api.EstaConfigurada && !string.IsNullOrWhiteSpace(api.ApiKey)
            ? new KeyValuePair<string, ApiExternaOptions>(ClaveFuentePropia, api)
            : null;
    }

    public async Task<ResumenConsulta> ConsultarAsync(string cedula, CancellationToken ct = default)
    {
        var cedulaNormalizada = CedulaValidator.Normalizar(cedula);
        var cronometro = Stopwatch.StartNew();

        // Las tres consultas se inician al mismo tiempo…
        var tareas = Fuentes
            .Select(f => _apiExterna.ConsultarAsync(f.Key, f.Value, cedulaNormalizada, ct))
            .ToList();

        // …y se espera a que terminen todas.
        var resultados = await Task.WhenAll(tareas);

        return new ResumenConsulta
        {
            Cedula = cedulaNormalizada,
            Resultados = resultados.ToList(),
            TiempoTotalMs = cronometro.ElapsedMilliseconds
        };
    }
}

/// <summary>Historial en memoria de las consultas de la sesión actual (mejora opcional).</summary>
public class HistorialConsultasService
{
    private readonly List<ResumenConsulta> _consultas = new();
    public IReadOnlyList<ResumenConsulta> Consultas => _consultas;

    public void Agregar(ResumenConsulta resumen)
    {
        _consultas.Insert(0, resumen);
        if (_consultas.Count > 10) _consultas.RemoveAt(_consultas.Count - 1);
    }
}
