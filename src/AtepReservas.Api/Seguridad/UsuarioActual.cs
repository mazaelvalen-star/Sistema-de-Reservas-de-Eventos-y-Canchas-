using System.Security.Claims;

namespace AtepReservas.Api.Seguridad;

/// <summary>
/// Quién hizo el pedido que se está atendiendo. Los services lo usan para anotar quién registró
/// cada reserva, pago, turno fijo y tarifa (RN25).
/// </summary>
public class UsuarioActual
{
    private readonly IHttpContextAccessor _http;

    public UsuarioActual(IHttpContextAccessor http)
    {
        _http = http;
    }

    /// <summary>
    /// El id del usuario que inició sesión, sacado del token. Todas las rutas que registran algo
    /// piden haber iniciado sesión, así que acá siempre hay uno.
    /// </summary>
    public int Id => IdDesde(_http.HttpContext?.User)
        ?? throw new InvalidOperationException("No hay un usuario con la sesión iniciada.");

    public static int? IdDesde(ClaimsPrincipal? usuario) =>
        int.TryParse(usuario?.FindFirst(Reclamos.Usuario)?.Value, out var id) ? id : null;

    /// <summary>
    /// ¿El perfil del usuario tiene este permiso? (RN19). Para los casos en que el permiso depende
    /// de lo que se pide, como registrar un evento oficial (RN33), y no alcanza con [Authorize].
    /// </summary>
    public bool Puede(string permiso) =>
        _http.HttpContext?.Items[AccesoService.ClaveItems] is Acceso acceso && acceso.Permisos.Contains(permiso);

    /// <summary>Si no tiene el permiso, corta el pedido con un 403 que dice cuál le falta.</summary>
    public void Exigir(string permiso)
    {
        if (!Puede(permiso))
            throw new Errors.SinPermisoException(permiso,
                (_http.HttpContext?.Items[AccesoService.ClaveItems] as Acceso)?.Perfil);
    }
}
