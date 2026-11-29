using System.ComponentModel.DataAnnotations;

namespace AtepReservas.Api.DTOs;

/// <summary>Un usuario, con su empleado, su perfil y lo que ese perfil puede hacer.</summary>
public record UsuarioDto(int IdUsuario, string NombreUsuario, int IdEmpleado, string Empleado, int IdPerfil,
    string Perfil, bool Activo, DateTime FechaAlta, DateTime? UltimoIngreso, List<string> Permisos);

/// <summary>Para darle un usuario a un empleado: POST /api/usuarios.</summary>
public class UsuarioCrearDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Indicá el empleado.")]
    public int IdEmpleado { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Indicá el perfil.")]
    public int IdPerfil { get; set; }

    [Required(ErrorMessage = "Falta el nombre de usuario.")]
    [RegularExpression(@"^[A-Za-z0-9._-]{3,50}$",
        ErrorMessage = "El nombre de usuario va de 3 a 50 letras sin tildes, números, puntos, guiones o guiones bajos.")]
    public string NombreUsuario { get; set; } = string.Empty;

    [Required(ErrorMessage = "Falta la clave.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La clave tiene que tener al menos 8 caracteres.")]
    public string Clave { get; set; } = string.Empty;
}

/// <summary>Para cambiarle el perfil a un usuario o volver a activarlo: PUT /api/usuarios/{id}.</summary>
public class UsuarioModificarDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Indicá el perfil.")]
    public int IdPerfil { get; set; }

    public bool Activo { get; set; } = true;
}

/// <summary>Para que un administrador le ponga una clave nueva a otro usuario: PUT /api/usuarios/{id}/clave.</summary>
public class ClaveNuevaDto
{
    [Required(ErrorMessage = "Falta la clave nueva.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La clave nueva tiene que tener al menos 8 caracteres.")]
    public string ClaveNueva { get; set; } = string.Empty;
}
