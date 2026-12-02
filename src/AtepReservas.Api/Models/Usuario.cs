namespace AtepReservas.Api.Models;

/// <summary>
/// La cuenta con la que un empleado entra al sistema (RN25). Tiene un solo perfil, que dice
/// qué puede hacer (RN19). La clave nunca se guarda: se guarda su hash (PBKDF2 con sal).
/// </summary>
public class Usuario
{
    public int IdUsuario { get; set; }
    public int IdEmpleado { get; set; }
    public int IdPerfil { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string ClaveHash { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;             // RN26: dado de baja, no entra
    /// <summary>RN29: la clave la puso el administrador; hasta cambiarla, no puede hacer otra cosa.</summary>
    public bool DebeCambiarClave { get; set; }
    public int IntentosFallidos { get; set; }            // RN30: claves incorrectas seguidas
    public DateTime? BloqueadoHasta { get; set; }        // RN30: null = no está bloqueado
    public DateTime FechaAlta { get; set; }
    public DateTime? UltimoIngreso { get; set; }

    public Empleado Empleado { get; set; } = null!;
    public Perfil Perfil { get; set; } = null!;
}
