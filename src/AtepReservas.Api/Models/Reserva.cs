namespace AtepReservas.Api.Models;

/// <summary>El centro del modelo: une cliente, espacios, horario y pagos.</summary>
public class Reserva
{
    public int IdReserva { get; set; }
    public int? IdCliente { get; set; }                // el titular; null en un evento oficial (RN24)
    public int IdUsuarioRegistro { get; set; }         // RN25: el empleado que la registró
    public int? IdTurnoFijo { get; set; }              // RN22: la semana de un turno fijo; null en las demás
    public DateTime FechaHoraInicio { get; set; }      // S2: horario con inicio y fin; las canchas, por hora
    public DateTime FechaHoraFin { get; set; }         // puede ser del día siguiente (eventos hasta las 4)
    public bool LlevaDecoracion { get; set; }          // RN17: ¿ingresan antes a decorar? sí/no
    public DateTime? IngresoDecoracion { get; set; }   // RN17: si decoran, ocupa el espacio desde esta hora
    public string? TipoEvento { get; set; }
    public int? CantidadInvitados { get; set; }        // RN16: se informa al dejar la seña
    public int? CantidadMesas { get; set; }            // RN16: el armado, elegido de una lista (C20: hasta 50)
    public int? SillasPorMesa { get; set; }            // RN28: hasta 12 sillas por mesa
    public string? DetalleArmado { get; set; }         // RN16: lo que no entra en las listas
    public decimal MontoTotal { get; set; }            // RN07; sigue la tarifa hasta pagarse del todo (RN21)
    public bool EventoOficial { get; set; }            // RN24: actividad del gremio: sin cliente y monto 0
    public EstadoReserva Estado { get; set; } = EstadoReserva.Pendiente;
    public DateTime FechaRegistro { get; set; }

    public Cliente? Cliente { get; set; }
    public Usuario UsuarioRegistro { get; set; } = null!;
    public TurnoFijo? TurnoFijo { get; set; }
    public List<ReservaEspacio> Espacios { get; set; } = new();
    public List<Pago> Pagos { get; set; } = new();
}
