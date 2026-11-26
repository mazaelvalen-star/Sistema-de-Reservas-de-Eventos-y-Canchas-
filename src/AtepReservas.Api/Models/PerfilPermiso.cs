namespace AtepReservas.Api.Models;

/// <summary>
/// Tabla intermedia de la relación muchos a muchos entre Perfil y Permiso. Su clave primaria
/// son las dos claves foráneas juntas, así un perfil no puede tener dos veces el mismo permiso.
/// </summary>
public class PerfilPermiso
{
    public int IdPerfil { get; set; }
    public int IdPermiso { get; set; }

    public Perfil Perfil { get; set; } = null!;
    public Permiso Permiso { get; set; } = null!;
}
