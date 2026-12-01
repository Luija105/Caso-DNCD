using ConsultaIntegradaDncd.Components;
using ConsultaIntegradaDncd.Configuration;
using ConsultaIntegradaDncd.Services;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

// ── Hosting (Render, Railway…): puerto en la variable PORT ───────────
var puerto = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(puerto) && int.TryParse(puerto, out var numeroPuerto))
    builder.WebHost.UseUrls($"http://0.0.0.0:{numeroPuerto}");

// La plataforma termina HTTPS en su proxy y reenvía HTTP: se leen las cabeceras X-Forwarded-*
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// Blazor Server: el código C# (y las API Keys) se ejecutan en el servidor,
// nunca se envían al navegador.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ── Configuración de las API externas ───────────────────────────────
// Valores base en appsettings.json / user-secrets / variables de entorno, y encima lo que se
// guarda desde la página "Configuración de APIs" (archivo apis-externas.json en el servidor).
var directorioDatos = ConfiguracionApisStore.ObtenerDirectorio(builder.Configuration, builder.Environment.ContentRootPath);
Directory.CreateDirectory(directorioDatos);
var archivoConfiguracion = Path.Combine(directorioDatos, ConfiguracionApisStore.NombreArchivo);

// Si hay copia en Supabase (Supabase:SecretKey definida), se descarga al arrancar. Así la
// configuración sobrevive aunque el hosting borre los archivos (Render gratis).
string estadoRemoto = "Copia en Supabase desactivada (falta Supabase:SecretKey).";
if (ConfiguracionRemotaSupabase.EstaConfigurada(builder.Configuration))
{
    try
    {
        var json = await ConfiguracionRemotaSupabase.DescargarAsync(builder.Configuration);
        if (json is not null)
        {
            await File.WriteAllTextAsync(archivoConfiguracion, json);
            estadoRemoto = "Configuración de APIs cargada desde Supabase.";
        }
        else
        {
            estadoRemoto = "Supabase conectado; todavía no hay configuración guardada.";
        }
    }
    catch (Exception ex)
    {
        estadoRemoto = $"No se pudo leer la configuración desde Supabase: {ex.Message}";
    }
}

builder.Configuration.AddJsonFile(archivoConfiguracion, optional: true, reloadOnChange: true);

builder.Services.Configure<ApisExternasOptions>(builder.Configuration.GetSection(ApisExternasOptions.Seccion));

// Un solo HttpClient para las API externas; el tiempo de espera de cada fuente se aplica
// por solicitud en ApiExternaService (así se puede cambiar sin reiniciar).
builder.Services.AddHttpClient(ApiExternaService.NombreCliente, c =>
{
    c.Timeout = Timeout.InfiniteTimeSpan;
    // Algunos servidores/proxies rechazan peticiones sin User-Agent
    c.DefaultRequestHeaders.UserAgent.ParseAdd("ConsultaIntegradaDncd/1.0 (proyecto academico Grupo D)");
});

builder.Services.AddSingleton<ConfiguracionApisStore>();

// Inicio de sesión de administradores con Supabase Auth (rol en app_metadata.rol)
builder.Services.AddHttpClient(SupabaseAuthService.NombreCliente, c => c.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddScoped<SupabaseAuthService>();
builder.Services.AddScoped<AdminSesionService>();

// Cliente de NUESTRA API (Grupo D) para la página de gestión de casos
builder.Services.AddHttpClient(DncdCasosService.NombreCliente, c =>
    c.Timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue<int?>("ApiDncd:TimeoutSegundos") ?? 10));
builder.Services.AddScoped<DncdCasosService>();

builder.Services.AddScoped<ApiExternaService>();
builder.Services.AddScoped<ConsultaIntegradaService>();
builder.Services.AddScoped<HistorialConsultasService>();

var app = builder.Build();

app.Services.GetRequiredService<ConfiguracionApisStore>().Inicializar(directorioDatos, estadoRemoto);
app.Logger.LogInformation("{Estado}", estadoRemoto);

app.UseForwardedHeaders();

// Comprobación de estado para el hosting
app.MapGet("/health", () => Results.Ok(new { estado = "ok", hora = DateTime.UtcNow }));

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
