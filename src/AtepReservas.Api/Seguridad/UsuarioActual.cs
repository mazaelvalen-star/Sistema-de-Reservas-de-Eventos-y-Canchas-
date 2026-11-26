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
}
