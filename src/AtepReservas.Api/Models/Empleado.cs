namespace AtepReservas.Api.Models;

/// <summary>
/// Una persona que trabaja en el complejo. Solo las que usan el sistema tienen usuario (RN25).
/// No se borra: se da de baja (RN26), y con eso su usuario deja de poder entrar.
/// </summary>
public class Empleado
{
    public int IdEmpleado { get; set; }
    public int IdDomicilio { get; set; }
    public string Dni { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string Cargo { get; set; } = string.Empty;   // ej.: Administrativa, Jefe del complejo
    public bool Activo { get; set; } = true;

    public Domicilio Domicilio { get; set; } = null!;
    public Usuario? Usuario { get; set; }               // uno a uno: a lo sumo un usuario
}
