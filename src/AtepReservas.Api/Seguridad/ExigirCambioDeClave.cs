using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Seguridad;

/// <summary>
/// RN29: la clave que pone el administrador (al crear un usuario o al blanquearle la clave) la
/// conoce él. Para que nadie pueda hacer cosas a nombre de otro, quien entra con una clave así solo
/// puede ver quién es y cambiarla: cualquier otro pedido se responde 403 con la regla CAMBIAR_CLAVE.
/// Va en Program.cs después de UseAuthentication, que es cuando ya se sabe quién hizo el pedido.
/// </summary>
public class ExigirCambioDeClave
{
    private readonly RequestDelegate _siguiente;

    public ExigirCambioDeClave(RequestDelegate siguiente)
    {
        _siguiente = siguiente;
    }

    public async Task InvokeAsync(HttpContext http, IProblemDetailsService problemas)
    {
        if (http.Items[AccesoService.ClaveItems] is Acceso { DebeCambiarClave: true } && !EstaPermitido(http.Request))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            var problema = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Tenés que cambiar la clave",
                Detail = "Entraste con una clave que te dio el administrador. Antes de seguir, cambiala por una que sepas solo vos.",
            };
            problema.Extensions["regla"] = "CAMBIAR_CLAVE";
            await problemas.WriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problema });
            return;
        }

        await _siguiente(http);
    }

    // Lo único que se puede hacer: ver quién es (GET /api/auth/yo) y cambiar la clave (PUT /api/auth/clave).
    private static bool EstaPermitido(HttpRequest pedido) =>
        (HttpMethods.IsGet(pedido.Method) && pedido.Path.Equals("/api/auth/yo", StringComparison.OrdinalIgnoreCase))
        || (HttpMethods.IsPut(pedido.Method) && pedido.Path.Equals("/api/auth/clave", StringComparison.OrdinalIgnoreCase));
}
