using AtepReservas.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Seguridad;

/// <summary>
/// Lo que puede hacer el usuario de un pedido: su perfil y sus permisos (RN19). DebeCambiarClave
/// dice que entró con una clave que le puso el administrador y todavía no la cambió (RN29).
/// </summary>
public record Acceso(int IdUsuario, string NombreUsuario, string Perfil, HashSet<string> Permisos,
    bool DebeCambiarClave);

/// <summary>
/// Carga el acceso del usuario una vez por pedido, apenas se valida su token (ver Program.cs).
/// Así, si a alguien lo dan de baja o le cambian el perfil, vale desde el pedido siguiente,
/// aunque su token todavía no haya vencido.
/// </summary>
public class AccesoService
{
    /// <summary>Dónde queda guardado el acceso durante el pedido (HttpContext.Items).</summary>
    public const string ClaveItems = "AtepReservas.Acceso";

    private readonly AtepDbContext _db;

    public AccesoService(AtepDbContext db)
    {
        _db = db;
    }

    /// <summary>RN26: un usuario dado de baja, o cuyo empleado se dio de baja, no tiene acceso.</summary>
    public async Task<Acceso?> CargarAsync(int idUsuario)
    {
        var usuario = await _db.Usuarios.AsNoTracking()
            .Where(u => u.IdUsuario == idUsuario && u.Activo && u.Empleado.Activo)
            .Select(u => new
            {
                u.IdUsuario,
                u.NombreUsuario,
                u.DebeCambiarClave,
                Perfil = u.Perfil.Nombre,
                Permisos = u.Perfil.Permisos.Select(pp => pp.Permiso.Codigo).ToList(),
            })
            .FirstOrDefaultAsync();

        return usuario is null
            ? null
            : new Acceso(usuario.IdUsuario, usuario.NombreUsuario, usuario.Perfil, usuario.Permisos.ToHashSet(),
                usuario.DebeCambiarClave);
    }
}
