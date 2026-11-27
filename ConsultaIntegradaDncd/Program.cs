using ConsultaIntegradaDncd.Components;
using ConsultaIntegradaDncd.Configuration;
using ConsultaIntegradaDncd.Services;

var builder = WebApplication.CreateBuilder(args);

// Blazor Server: el código C# (y las API Keys) se ejecutan en el servidor,
// nunca se envían al navegador.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ── Configuración de las API externas ───────────────────────────────
// URLs en appsettings.json; API Keys en user-secrets / variables de entorno.
var seccionApis = builder.Configuration.GetSection(ApisExternasOptions.Seccion);
builder.Services.Configure<ApisExternasOptions>(seccionApis);

// Un HttpClient con nombre por cada fuente, con su propio tiempo de espera.
foreach (var fuente in seccionApis.GetChildren())
{
    var timeout = fuente.GetValue<int?>(nameof(ApiExternaOptions.TimeoutSegundos)) ?? 10;
    builder.Services.AddHttpClient(fuente.Key, c => c.Timeout = TimeSpan.FromSeconds(timeout));
}

builder.Services.AddScoped<ApiExternaService>();
builder.Services.AddScoped<ConsultaIntegradaService>();
builder.Services.AddScoped<HistorialConsultasService>();

var app = builder.Build();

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
