using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// ── Hosting: puerto asignado por la plataforma ───────────────────────
// Render, Railway, Fly.io, etc. indican el puerto en la variable PORT.
var puerto = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(puerto) && int.TryParse(puerto, out var numeroPuerto))
    builder.WebHost.UseUrls($"http://0.0.0.0:{numeroPuerto}");

// ── Hosting: la plataforma termina HTTPS en su proxy y nos reenvía HTTP ──
// Con esto la app sabe que la petición original era HTTPS (evita bucles de
// redirección y hace que Swagger use la URL correcta).
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

bool swaggerHabilitado = builder.Configuration.GetValue("Swagger:Habilitado", true);

// ── CORS: permite consultas desde los otros grupos ──────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("PermitirTodo", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(o =>
    {
        // Errores de validación (POST/PATCH) con el mismo formato que el resto de la API
        o.InvalidModelStateResponseFactory = context =>
        {
            var errores = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Dato inválido." : e.ErrorMessage)
                .Distinct()
                .ToList();
            return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new
            {
                success = false,
                error = string.Join(" ", errores),
                errores
            });
        };
    });
builder.Services.AddHttpClient("Supabase", c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "API DNCD - Casos y Expedientes (Grupo D)",
        Version = "v1",
        Description =
            "API del Grupo D (proyecto académico, datos ficticios). " +
            "Todas las operaciones requieren el encabezado **X-API-Key**: pulse **Authorize** y escriba la clave " +
            "que le entregó el Grupo D. Los otros grupos solo pueden consultar; crear, cambiar estado y eliminar " +
            "están reservados al Grupo D (403 para el resto)."
    });

    // Descripciones de los comentarios /// del controlador
    var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);

    // Muestra el campo X-API-Key en Swagger UI
    c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        In = ParameterLocation.Header,
        Name = "X-API-Key",
        Type = SecuritySchemeType.ApiKey,
        Description = "Ingresa la API Key proporcionada por el Grupo D"
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("ApiKey", document)] = new List<string>()
    });
});

var app = builder.Build();

app.UseForwardedHeaders();

// ── Swagger (activo por defecto para las pruebas entre grupos) ──────
// Se puede apagar con Swagger:Habilitado = false (variable Swagger__Habilitado).
if (swaggerHabilitado)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("v1/swagger.json", "API DNCD v1");   // ruta relativa: funciona detrás de proxies
        c.RoutePrefix = "swagger";
        c.DocumentTitle = "API DNCD · Grupo D";
        c.EnablePersistAuthorization();   // recuerda la API Key escrita en Authorize
        c.DisplayRequestDuration();
    });
}

// ── Rutas públicas (sin API Key) ─────────────────────────────────────
// "/"       → abre la documentación (o un resumen si Swagger está apagado)
// "/health" → comprobación de estado para la plataforma de hosting
app.MapGet("/", () => swaggerHabilitado
        ? Results.Redirect("/swagger")
        : Results.Ok(new { api = "API DNCD - Grupo D", endpoint = "/api/casos?cedula=", documentacion = "deshabilitada" }))
   .ExcludeFromDescription();
// /health también indica QUÉ grupos tienen clave cargada (solo los nombres, nunca los valores),
// para comprobar que las variables ApiKeys__GrupoX del hosting están bien escritas.
app.MapGet("/health", (IConfiguration configuracion) => Results.Ok(new
   {
       estado = "ok",
       hora = DateTime.UtcNow,
       clientesConClave = ObtenerClavesValidas(configuracion).Keys.OrderBy(k => k),
       baseDeDatosConfigurada = !string.IsNullOrWhiteSpace(configuracion["Supabase:Key"])
   }))
   .ExcludeFromDescription();

// ── CORS ────────────────────────────────────────────────────────────
app.UseCors("PermitirTodo");

// ── Middleware de API Key ────────────────────────────────────────────
// Cada grupo tiene su propia clave, en la sección "ApiKeys" (nombre → clave):
//   ApiKeys:GrupoA, ApiKeys:GrupoB, ApiKeys:GrupoC, …
// También se acepta la clave única "ApiKey" (compatibilidad con la versión anterior).
// Las claves NO están en appsettings.json (repositorio público): se configuran con
// user-secrets en desarrollo o con variables de entorno en el servidor
// (ApiKeys__GrupoA, …). Una clave vacía queda desactivada (revocada).
app.Use(async (context, next) =>
{
    // Excluir Swagger, la raíz, /health y el preflight CORS del requisito de API Key
    if (context.Request.Path.StartsWithSegments("/swagger") ||
        context.Request.Path == "/" ||
        context.Request.Path.StartsWithSegments("/health") ||
        HttpMethods.IsOptions(context.Request.Method))
    {
        await next();
        return;
    }

    var configuracion = context.RequestServices.GetRequiredService<IConfiguration>();
    var clavesValidas = ObtenerClavesValidas(configuracion);

    if (clavesValidas.Count == 0)
    {
        // Falla cerrada: si el servidor no tiene claves configuradas, no se responde ningún dato.
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new
        {
            success = false,
            error = "El servidor no tiene API Keys configuradas."
        });
        return;
    }

    var apiKey = context.Request.Headers["X-API-Key"].FirstOrDefault();
    var cliente = string.IsNullOrWhiteSpace(apiKey) ? null : BuscarCliente(clavesValidas, apiKey);

    if (cliente is null)
    {
        // Mensaje específico para que quien consume la API sepa qué corregir
        string error;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            error = "La API Key enviada en X-API-Key no corresponde a ningún grupo autorizado. " +
                    "Verifique que copió la clave completa, sin espacios ni comillas.";
        }
        else
        {
            var encabezadosParecidos = new[] { "API_KEY", "ApiKey", "apikey", "api-key", "X_API_KEY", "Authorization" }
                .Where(h => context.Request.Headers.ContainsKey(h)).ToList();
            var claveEnUrl = context.Request.Query.Keys.Any(k => k.Contains("key", StringComparison.OrdinalIgnoreCase));
            error = encabezadosParecidos.Count > 0
                ? $"Falta la API Key: se recibió el encabezado '{encabezadosParecidos[0]}', pero el nombre correcto es 'X-API-Key'."
                : claveEnUrl
                    ? "Falta la API Key: debe enviarse en el encabezado 'X-API-Key', no en la URL."
                    : "Falta la API Key. Envíela en el encabezado 'X-API-Key'.";
        }

        app.Logger.LogWarning("Acceso rechazado a {Ruta}: {Motivo}", context.Request.Path, error);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { success = false, error });
        return;
    }

    // Operaciones de escritura (crear, cambiar estado, eliminar): solo los clientes de
    // "ClientesConEscritura" (por defecto GrupoD). Los demás grupos solo pueden consultar.
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        var conEscritura = configuracion.GetSection("ClientesConEscritura").Get<string[]>() ?? new[] { "GrupoD" };
        if (!conEscritura.Contains(cliente, StringComparer.OrdinalIgnoreCase))
        {
            app.Logger.LogWarning("{Cliente} intentó {Metodo} {Ruta} sin permiso de escritura.",
                cliente, context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                error = "Esta API Key solo tiene permiso de consulta."
            });
            return;
        }
    }

    // Se registra qué grupo hizo la consulta (nunca la clave).
    context.Items["ClienteApi"] = cliente;
    app.Logger.LogInformation("Consulta de {Cliente}: {Metodo} {Ruta}{Query}",
        cliente, context.Request.Method, context.Request.Path, context.Request.QueryString);

    await next();
});

app.UseHttpsRedirection();
app.MapControllers();

app.Run();

// Lee las claves activas: nombre del cliente → clave.
static Dictionary<string, string> ObtenerClavesValidas(IConfiguration configuracion)
{
    var claves = configuracion.GetSection("ApiKeys").GetChildren()
        .Where(c => !string.IsNullOrWhiteSpace(c.Value))
        .ToDictionary(c => c.Key, c => c.Value!.Trim());

    var claveUnica = configuracion["ApiKey"];
    if (!string.IsNullOrWhiteSpace(claveUnica))
        claves.TryAdd("ClaveGeneral", claveUnica.Trim());

    return claves;
}

// Devuelve el nombre del cliente dueño de la clave, o null si no coincide con ninguna.
// Se comparan todas las claves en tiempo constante para no dar pistas por tiempo de respuesta.
static string? BuscarCliente(Dictionary<string, string> claves, string apiKey)
{
    var recibida = Encoding.UTF8.GetBytes(apiKey.Trim());
    string? encontrado = null;
    foreach (var (cliente, clave) in claves)
    {
        if (CryptographicOperations.FixedTimeEquals(recibida, Encoding.UTF8.GetBytes(clave)))
            encontrado ??= cliente;
    }
    return encontrado;
}
