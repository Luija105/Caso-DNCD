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
    private readonly ApiExternaService _apiExterna;
    private readonly IOptionsMonitor<ApisExternasOptions> _opciones;

    public ConsultaIntegradaService(ApiExternaService apiExterna, IOptionsMonitor<ApisExternasOptions> opciones)
    {
        _apiExterna = apiExterna;
        _opciones = opciones;
    }

    /// <summary>Todas las fuentes configuradas, ordenadas por grupo (A, B, C).</summary>
    public IReadOnlyList<KeyValuePair<string, ApiExternaOptions>> TodasLasFuentes =>
        _opciones.CurrentValue.OrderBy(f => f.Value.Grupo).ThenBy(f => f.Key).ToList();

    /// <summary>Fuentes activas: las que se consultan.</summary>
    public IReadOnlyList<KeyValuePair<string, ApiExternaOptions>> Fuentes =>
        TodasLasFuentes.Where(f => f.Value.Activa).ToList();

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
