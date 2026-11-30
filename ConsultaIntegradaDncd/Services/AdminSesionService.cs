namespace ConsultaIntegradaDncd.Services;

/// <summary>
/// Sesión para la página "Configuración de APIs".
/// Se inicia con un usuario registrado en Supabase Auth (correo y contraseña).
/// Opcionalmente, si Supabase:RolAdmin tiene un valor, además exige ese rol en app_metadata.rol.
/// La sesión dura mientras la pestaña esté abierta (un circuito de Blazor Server).
/// </summary>
public class AdminSesionService
{
    private const int MaxIntentos = 5;
    private readonly SupabaseAuthService _auth;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminSesionService> _logger;
    private int _intentosFallidos;

    public AdminSesionService(SupabaseAuthService auth, IConfiguration configuration, ILogger<AdminSesionService> logger)
    {
        _auth = auth;
        _configuration = configuration;
        _logger = logger;
    }

    public bool Autenticado { get; private set; }
    public string? Email { get; private set; }
    public string? Rol { get; private set; }

    public bool Configurado => _auth.EstaConfigurado;
    public bool Bloqueado => _intentosFallidos >= MaxIntentos;
    /// <summary>
    /// Rol exigido (app_metadata.rol). Vacío = basta con ser un usuario registrado en Supabase.
    /// </summary>
    public string? RolRequerido => _configuration["Supabase:RolAdmin"] is { Length: > 0 } r ? r : null;

    /// <summary>Devuelve null si entra, o el mensaje de error para mostrar.</summary>
    public async Task<string?> IniciarSesionAsync(string? email, string? password)
    {
        if (Bloqueado) return "Demasiados intentos fallidos. Recargue la página para volver a intentarlo.";
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return "Escriba su correo y contraseña.";

        var r = await _auth.IniciarSesionAsync(email, password);
        if (!r.Exito)
        {
            _intentosFallidos++;
            return r.Mensaje;
        }

        if (RolRequerido is not null && !string.Equals(r.Rol, RolRequerido, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("{Email} inició sesión sin rol de administrador (rol: {Rol}).", r.Email, r.Rol ?? "ninguno");
            return $"Su usuario ({r.Email}) no tiene el rol \"{RolRequerido}\". Pida a un administrador que se lo asigne en Supabase.";
        }

        Autenticado = true;
        Email = r.Email;
        Rol = r.Rol;
        _intentosFallidos = 0;
        _logger.LogInformation("{Email} entró a la configuración de APIs.", Email);
        return null;
    }

    public void CerrarSesion()
    {
        Autenticado = false;
        Email = null;
        Rol = null;
    }
}
