using System.ComponentModel.DataAnnotations;

namespace AtepReservas.Api.DTOs;

/// <summary>Lo que se manda para iniciar sesión: POST /api/auth/login.</summary>
public class LoginDto
{
    [Required(ErrorMessage = "Falta el nombre de usuario.")]
    [StringLength(50)]
    public string NombreUsuario { get; set; } = string.Empty;

    [Required(ErrorMessage = "Falta la clave.")]
    public string Clave { get; set; } = string.Empty;
}

/// <summary>
/// Lo que devuelve el login: el token, hasta cuándo vale (en hora UTC) y los datos del usuario.
/// El token se manda en cada pedido, en el encabezado Authorization: Bearer {token}.
/// </summary>
public record SesionDto(string Token, DateTime Expira, UsuarioDto Usuario);

/// <summary>
/// Para que cada uno cambie su propia clave: PUT /api/auth/clave. También es como se reemplaza la
/// clave temporal que puso el administrador (RN29).
/// </summary>
public class CambioDeClaveDto
{
    [Required(ErrorMessage = "Falta la clave actual.")]
    public string ClaveActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "Falta la clave nueva.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La clave nueva tiene que tener al menos 8 caracteres.")]
    public string ClaveNueva { get; set; } = string.Empty;
}

/// <summary>RN29: para pedir un código de recuperación: POST /api/auth/recuperar.</summary>
public class RecuperarClaveDto
{
    [Required(ErrorMessage = "Escribí tu nombre de usuario.")]
    [StringLength(50)]
    public string NombreUsuario { get; set; } = string.Empty;
}

/// <summary>RN29: para poner una clave nueva con el código que llegó por email: POST /api/auth/recuperar/confirmar.</summary>
public class ConfirmarRecuperacionDto
{
    [Required(ErrorMessage = "Escribí tu nombre de usuario.")]
    [StringLength(50)]
    public string NombreUsuario { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribí el código que te llegó por email.")]
    [RegularExpression(Patron.Codigo, ErrorMessage = Patron.MensajeCodigo)]
    public string Codigo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Falta la clave nueva.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La clave nueva tiene que tener al menos 8 caracteres.")]
    public string ClaveNueva { get; set; } = string.Empty;
}

/// <summary>Lo que responde el pedido de un código. Es el mismo mensaje exista o no el usuario.</summary>
public record MensajeDto(string Mensaje);
