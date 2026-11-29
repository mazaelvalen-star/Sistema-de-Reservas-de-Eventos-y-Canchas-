using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace AtepReservas.Api.Seguridad;

/// <summary>
/// Lo que hace la API en cada paso de la validación del token. Sin esto, un 401 o un 403 vuelven
/// vacíos; así vuelven con el mismo formato que los demás errores (RNF02).
/// </summary>
public static class EventosDeSesion
{
    public const string MensajeDeBaja = "Tu usuario no existe o está dado de baja.";

    public static JwtBearerEvents Crear() => new()
    {
        // El token es válido: se carga qué puede hacer su usuario. Si lo dieron de baja, el
        // pedido se rechaza aunque el token no haya vencido (RN26).
        OnTokenValidated = async contexto =>
        {
            var accesos = contexto.HttpContext.RequestServices.GetRequiredService<AccesoService>();
            var id = UsuarioActual.IdDesde(contexto.Principal);
            var acceso = id is null ? null : await accesos.CargarAsync(id.Value);
            if (acceso is null)
            {
                contexto.Fail(MensajeDeBaja);
                return;
            }
            contexto.HttpContext.Items[AccesoService.ClaveItems] = acceso;
        },

        // 401: falta el token, venció, no es válido o el usuario está dado de baja.
        OnChallenge = async contexto =>
        {
            contexto.HandleResponse();   // la respuesta la arma esta función
            var detalle = contexto.AuthenticateFailure switch
            {
                null => "Hay que iniciar sesión: falta el token (encabezado Authorization: Bearer ...).",
                SecurityTokenExpiredException => "La sesión venció. Volvé a iniciar sesión.",
                { Message: MensajeDeBaja } => MensajeDeBaja,
                _ => "El token no es válido. Volvé a iniciar sesión.",
            };
            await EscribirAsync(contexto.HttpContext, StatusCodes.Status401Unauthorized, "No autorizado", detalle, "SESION");
        },

        // 403: la sesión es válida, pero el perfil no tiene el permiso (RN19).
        OnForbidden = async contexto =>
        {
            var http = contexto.HttpContext;
            var faltante = http.Items[PermisoHandler.ClavePermisoFaltante] as string;
            var perfil = (http.Items[AccesoService.ClaveItems] as Acceso)?.Perfil;
            var detalle = faltante is null
                ? "Tu perfil no tiene permiso para hacer esto."
                : $"Tu perfil ({perfil}) no tiene el permiso {faltante}.";
            await EscribirAsync(http, StatusCodes.Status403Forbidden, "Sin permiso", detalle, "PERMISO");
        },
    };

    private static async Task EscribirAsync(HttpContext http, int status, string titulo, string detalle, string regla)
    {
        http.Response.StatusCode = status;
        var problema = new ProblemDetails { Status = status, Title = titulo, Detail = detalle };
        problema.Extensions["regla"] = regla;
        var servicio = http.RequestServices.GetRequiredService<IProblemDetailsService>();
        await servicio.WriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problema });
    }
}
