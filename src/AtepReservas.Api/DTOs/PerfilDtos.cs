using System.ComponentModel.DataAnnotations;

namespace AtepReservas.Api.DTOs;

/// <summary>Un perfil con sus permisos y cuántos usuarios lo tienen.</summary>
public record PerfilDto(int IdPerfil, string Nombre, string? Descripcion, List<string> Permisos, int Usuarios);

public record PermisoDto(int IdPermiso, string Codigo, string Descripcion);

/// <summary>Para crear un perfil: POST /api/perfiles.</summary>
public class PerfilCrearDto
{
    [Required(ErrorMessage = "El nombre del perfil es obligatorio.")]
    [StringLength(50, ErrorMessage = "El nombre tiene como mucho 50 caracteres.")]
    [RegularExpression(Patron.TextoCorto, ErrorMessage = "El nombre: " + Patron.MensajeTextoCorto)]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "La descripción tiene como mucho 200 caracteres.")]
    [RegularExpression(Patron.TextoLibre, ErrorMessage = "La descripción: " + Patron.MensajeTextoLibre)]
    public string? Descripcion { get; set; }

    /// <summary>Los códigos de los permisos, por ejemplo ["RESERVAS_GESTIONAR", "PAGOS_REGISTRAR"].</summary>
    public List<string> Permisos { get; set; } = new();
}

/// <summary>Para cambiar los permisos de un perfil: PUT /api/perfiles/{id}/permisos. Reemplaza la lista entera.</summary>
public class PermisosDelPerfilDto
{
    public List<string> Permisos { get; set; } = new();
}
