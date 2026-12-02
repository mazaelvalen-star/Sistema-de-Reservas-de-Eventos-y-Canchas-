namespace AtepReservas.Api.Models;

/// <summary>
/// Una persona que trabaja en el complejo. Solo las que usan el sistema tienen usuario (RN25).
/// No se borra: se da de baja (RN26), y con eso su usuario deja de poder entrar.
/// </summary>
public class Empleado
{
    public int IdEmpleado { get; set; }
    public string Dni { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Email { get; set; }                  // RN29: adonde llega el código para recuperar la clave
    public string Cargo { get; set; } = string.Empty;   // ej.: Administrativa, Jefe del complejo
    public bool Activo { get; set; } = true;
    public DateTime FechaAlta { get; set; }

    // Uno a uno: la clave foránea está en DOMICILIO (domicilio.id_empleado), desde el DER v9.
    public Domicilio Domicilio { get; set; } = null!;
    public Usuario? Usuario { get; set; }               // uno a uno: a lo sumo un usuario
}
