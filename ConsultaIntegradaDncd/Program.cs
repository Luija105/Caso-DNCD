using ConsultaIntegradaDncd.Components;
using ConsultaIntegradaDncd.Configuration;
using ConsultaIntegradaDncd.Services;

var builder = WebApplication.CreateBuilder(args);

// Blazor Server: el código C# (y las API Keys) se ejecutan en el servidor,
// nunca se envían al navegador.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ── Configuración de las API externas ───────────────────────────────
// Valores base en appsettings.json / user-secrets / variables de entorno, y encima lo que se
// guarda desde la página "Configuración de APIs" (archivo apis-externas.json en el servidor).
var directorioDatos = ConfiguracionApisStore.ObtenerDirectorio(builder.Configuration, builder.Environment.ContentRootPath);
Directory.CreateDirectory(directorioDatos);
builder.Configuration.AddJsonFile(Path.Combine(directorioDatos, ConfiguracionApisStore.NombreArchivo),
                                  optional: true, reloadOnChange: true);

builder.Services.Configure<ApisExternasOptions>(builder.Configuration.GetSection(ApisExternasOptions.Seccion));

// Un solo HttpClient para las API externas; el tiempo de espera de cada fuente se aplica
// por solicitud en ApiExternaService (así se puede cambiar sin reiniciar).
builder.Services.AddHttpClient(ApiExternaService.NombreCliente, c => c.Timeout = Timeout.InfiniteTimeSpan);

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

app.Services.GetRequiredService<ConfiguracionApisStore>().Inicializar(directorioDatos);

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
