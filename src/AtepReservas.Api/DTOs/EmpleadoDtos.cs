using System.ComponentModel.DataAnnotations;

namespace AtepReservas.Api.DTOs;

/// <summary>Un empleado del complejo. NombreUsuario es null si no usa el sistema.</summary>
public record EmpleadoDto(int IdEmpleado, string Dni, string Nombre, string Apellido, string? Telefono,
    string Cargo, bool Activo, string? NombreUsuario, DomicilioDto Domicilio);

/// <summary>Para crear (POST) o modificar (PUT) un empleado, con su domicilio adentro.</summary>
public class EmpleadoGuardarDto
{
    // La expresión regular es la misma que el CHECK ck_empleado_dni de la base.
    [Required(ErrorMessage = "El DNI es obligatorio.")]
    [RegularExpression(@"^\d{7,8}$", ErrorMessage = "El DNI son 7 u 8 números, sin puntos ni espacios.")]
    public string Dni { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(60)]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(60)]
    public string Apellido { get; set; } = string.Empty;

    [StringLength(25)]
    public string? Telefono { get; set; }

    [Required(ErrorMessage = "El cargo es obligatorio.")]
    [StringLength(60)]
    public string Cargo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Falta el domicilio del empleado.")]
    public DomicilioGuardarDto? Domicilio { get; set; }

    /// <summary>En el PUT, false lo da de baja (igual que DELETE) y true lo vuelve a dar de alta.</summary>
    public bool Activo { get; set; } = true;
}
