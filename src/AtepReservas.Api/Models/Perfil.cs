namespace AtepReservas.Api.Models;

/// <summary>Un conjunto de permisos, como Administrador o Administrativo (RN19).</summary>
public class Perfil
{
    public int IdPerfil { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Descripcion { get; set; }

    // Muchos a muchos con Permiso, a través de la tabla perfil_permiso.
    public List<PerfilPermiso> Permisos { get; set; } = new();
    public List<Usuario> Usuarios { get; set; } = new();
}
