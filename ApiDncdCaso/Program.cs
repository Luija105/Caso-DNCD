using System.Security.Cryptography;
using System.Text;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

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

builder.Services.AddControllers();
builder.Services.AddHttpClient("Supabase", c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API DNCD - Casos y Expedientes (Grupo D)", Version = "v1" });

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

// ── Swagger siempre activo (para pruebas entre grupos) ──────────────
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "API DNCD v1");
    c.RoutePrefix = "swagger";
});

// ── CORS ────────────────────────────────────────────────────────────
app.UseCors("PermitirTodo");

// ── Middleware de API Key ────────────────────────────────────────────
// La clave NO está en appsettings.json (repositorio público). Se configura con
// user-secrets en desarrollo o con la variable de entorno "ApiKey" en el servidor.
app.Use(async (context, next) =>
{
    // Excluir rutas de Swagger y preflight CORS del requisito de API Key
    if (context.Request.Path.StartsWithSegments("/swagger") ||
        HttpMethods.IsOptions(context.Request.Method))
    {
        await next();
        return;
    }

    var validKey = context.RequestServices.GetRequiredService<IConfiguration>()["ApiKey"];
    if (string.IsNullOrWhiteSpace(validKey))
    {
        // Falla cerrada: si el servidor no tiene clave configurada, no se responde ningún dato.
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsJsonAsync(new
        {
            success = false,
            error = "El servidor no tiene una API Key configurada."
        });
        return;
    }

    var apiKey = context.Request.Headers["X-API-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(apiKey) ||
        !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(apiKey), Encoding.UTF8.GetBytes(validKey)))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            success = false,
            error = "API Key inválida o ausente. Incluye el encabezado X-API-Key."
        });
        return;
    }

    await next();
});

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
