namespace ConsultaIntegradaDncd.Models;

public enum EstadoConsulta
{
    ConRegistros,
    SinRegistros,
    Error
}

/// <summary>Resultado ya procesado de una API externa, listo para mostrarse.</summary>
public class ResultadoFuente
{
    public string Clave { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public string Grupo { get; init; } = string.Empty;
    public EstadoConsulta Estado { get; set; }

    /// <summary>Mensaje para el usuario (detalle del error o aviso).</summary>
    public string Mensaje { get; set; } = string.Empty;

    /// <summary>Código HTTP recibido (null si no hubo respuesta: timeout, conexión, etc.).</summary>
    public int? CodigoHttp { get; set; }

    public long TiempoMs { get; set; }

    /// <summary>Registros ya convertidos a texto (columna → valor).</summary>
    public List<Dictionary<string, string>> Registros { get; set; } = new();

    /// <summary>Columnas en el orden en que aparecen en los registros.</summary>
    public List<string> Columnas =>
        Registros.SelectMany(r => r.Keys).Distinct().ToList();
}

/// <summary>Resumen general de una consulta (RF-05).</summary>
public class ResumenConsulta
{
    public string Cedula { get; init; } = string.Empty;
    public DateTime Fecha { get; init; } = DateTime.Now;
    public long TiempoTotalMs { get; set; }
    public List<ResultadoFuente> Resultados { get; init; } = new();

    public int ApisConsultadas => Resultados.Count;
    public int ConRegistros => Resultados.Count(r => r.Estado == EstadoConsulta.ConRegistros);
    public int SinRegistros => Resultados.Count(r => r.Estado == EstadoConsulta.SinRegistros);
    public int ConErrores => Resultados.Count(r => r.Estado == EstadoConsulta.Error);
    public int TotalRegistros => Resultados.Sum(r => r.Registros.Count);
}
