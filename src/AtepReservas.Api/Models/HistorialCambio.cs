namespace AtepReservas.Api.Models;

/// <summary>
/// RN31: una fila del historial de cambios. La escribe la API sola cada vez que se guarda un alta,
/// un cambio o una baja (Auditoria/RegistroDeCambios.cs), en la misma transacción. Nadie la
/// puede modificar ni borrar: lo impiden dos triggers de la base.
/// </summary>
public class HistorialCambio
{
    public long IdHistorial { get; set; }
    public DateTime FechaHora { get; set; }
    public int? IdUsuario { get; set; }               // quién lo hizo; null = el sistema solo
    public string Tabla { get; set; } = string.Empty; // la tabla que cambió: reserva, pago, tarifa...
    public int IdRegistro { get; set; }               // la clave primaria de la fila que cambió
    public int? IdReserva { get; set; }               // la reserva a la que pertenece, si es de una
    public AccionHistorial Accion { get; set; }
    public string? Detalle { get; set; }              // JSON: [{ campo, antes, despues }]
    public string? Motivo { get; set; }               // lo que escribió el usuario, o qué hizo el sistema

    public Usuario? Usuario { get; set; }
}
