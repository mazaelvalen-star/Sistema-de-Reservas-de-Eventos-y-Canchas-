using System.ComponentModel.DataAnnotations;

namespace AtepReservas.Api.DTOs;

/// <summary>
/// Un empleado del complejo. NombreUsuario es null si no usa el sistema. Email es adonde le llega el
/// código si se olvida la clave (RN29).
/// </summary>
public record EmpleadoDto(int IdEmpleado, string Dni, string Nombre, string Apellido, string? Telefono,
    string? Email, string Cargo, bool Activo, DateTime FechaAlta, string? NombreUsuario, DomicilioDto Domicilio);

/// <summary>Para crear (POST) o modificar (PUT) un empleado, con su domicilio adentro.</summary>
public class EmpleadoGuardarDto
{
    // La expresión regular es la misma que el CHECK ck_empleado_dni de la base.
    [Required(ErrorMessage = "El DNI es obligatorio.")]
    [RegularExpression(Patron.Dni, ErrorMessage = Patron.MensajeDni)]
    public string Dni { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(60, ErrorMessage = "El nombre tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.Persona, ErrorMessage = Patron.MensajeNombre)]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(60, ErrorMessage = "El apellido tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.Persona, ErrorMessage = Patron.MensajeApellido)]
    public string Apellido { get; set; } = string.Empty;

    [RegularExpression(Patron.Telefono, ErrorMessage = Patron.MensajeTelefono)]
    public string? Telefono { get; set; }

    /// <summary>RN29: sin email no puede recuperar la clave solo: se la tiene que blanquear el administrador.</summary>
    [StringLength(120, ErrorMessage = "El email tiene como mucho 120 caracteres.")]
    [RegularExpression(Patron.Email, ErrorMessage = Patron.MensajeEmail)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "El cargo es obligatorio.")]
    [StringLength(60, ErrorMessage = "El cargo tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.Cargo, ErrorMessage = Patron.MensajeCargo)]
    public string Cargo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Falta el domicilio del empleado.")]
    public DomicilioGuardarDto? Domicilio { get; set; }

    /// <summary>En el PUT, false lo da de baja (igual que DELETE) y true lo vuelve a dar de alta.</summary>
    public bool Activo { get; set; } = true;
}
