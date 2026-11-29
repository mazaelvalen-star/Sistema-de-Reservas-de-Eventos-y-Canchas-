using Microsoft.AspNetCore.Authorization;

namespace AtepReservas.Api.Seguridad;

/// <summary>Lo que pide una política: que el perfil del usuario tenga este permiso (RN19).</summary>
public class PermisoRequerido : IAuthorizationRequirement
{
    public PermisoRequerido(string codigo)
    {
        Codigo = codigo;
    }

    public string Codigo { get; }
}

/// <summary>
/// Decide si se cumple un PermisoRequerido, con el acceso que cargó AccesoService al validar el
/// token. Si no se cumple, anota qué permiso faltó, para que la respuesta 403 lo diga.
/// </summary>
public class PermisoHandler : AuthorizationHandler<PermisoRequerido>
{
    public const string ClavePermisoFaltante = "AtepReservas.PermisoFaltante";

    private readonly IHttpContextAccessor _http;

    public PermisoHandler(IHttpContextAccessor http)
    {
        _http = http;
    }

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext contexto, PermisoRequerido requisito)
    {
        var http = _http.HttpContext;
        if (http?.Items[AccesoService.ClaveItems] is Acceso acceso && acceso.Permisos.Contains(requisito.Codigo))
            contexto.Succeed(requisito);
        else if (http is not null)
            http.Items[ClavePermisoFaltante] = requisito.Codigo;
        return Task.CompletedTask;
    }
}
