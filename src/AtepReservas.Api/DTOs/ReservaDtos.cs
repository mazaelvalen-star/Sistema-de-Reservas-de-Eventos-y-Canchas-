using System.ComponentModel.DataAnnotations;
using AtepReservas.Api.Models;

namespace AtepReservas.Api.DTOs;

/// <summary>
/// Lo que se puede cambiar de una reserva (PUT): el horario y los datos del evento.
/// Los espacios y el monto no se cambian: para eso se cancela y se hace otra.
/// Las fechas van en hora local y sin "Z", por ejemplo "2027-04-10T21:00:00".
/// </summary>
public class ReservaModificarDto
{
    [Required(ErrorMessage = "Falta la fecha y hora de inicio.")]
    public DateTime? FechaHoraInicio { get; set; }

    [Required(ErrorMessage = "Falta la fecha y hora de fin.")]
    public DateTime? FechaHoraFin { get; set; }

    /// <summary>
    /// RN17 (cátedra, 01/12/2026): ¿ingresan antes a decorar? Si es true, hace falta
    /// IngresoDecoracion; si es false, no se manda. Si no se manda, se deduce de IngresoDecoracion.
    /// </summary>
    public bool? LlevaDecoracion { get; set; }

    public DateTime? IngresoDecoracion { get; set; }   // RN17

    [StringLength(60, ErrorMessage = "El tipo de evento tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.TextoCorto, ErrorMessage = "El tipo de evento: " + Patron.MensajeTextoCorto)]
    public string? TipoEvento { get; set; }

    [Range(1, 5000, ErrorMessage = "La cantidad de invitados es un número entre 1 y 5000.")]
    public int? CantidadInvitados { get; set; }        // RN16

    /// <summary>RN16: el armado se elige de una lista. SUPUESTO C20: hasta 50 mesas.</summary>
    [Range(1, 50, ErrorMessage = "La cantidad de mesas es un número entre 1 y 50.")]
    public int? CantidadMesas { get; set; }

    /// <summary>RN28 (cátedra, 01/12/2026): cada mesa lleva como mucho 12 sillas.</summary>
    [Range(1, 12, ErrorMessage = "Cada mesa lleva entre 1 y 12 sillas.")]
    public int? SillasPorMesa { get; set; }

    /// <summary>RN16: lo que no entra en las listas, como la mesa dulce o un tablón.</summary>
    [StringLength(500, ErrorMessage = "El detalle del armado tiene como mucho 500 caracteres.")]
    [RegularExpression(Patron.TextoLibre, ErrorMessage = "El detalle del armado: " + Patron.MensajeTextoLibre)]
    public string? DetalleArmado { get; set; }
}

/// <summary>
/// Para crear una reserva (POST): lo modificable, más el cliente, los espacios y si es un evento
/// oficial. EventoOficial no se puede cambiar después: para eso se cancela y se hace otra.
/// </summary>
public class ReservaCrearDto : ReservaModificarDto
{
    /// <summary>El titular. Va siempre, salvo en un evento oficial del gremio (RN24), que no tiene cliente.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Indicá el cliente.")]
    public int? IdCliente { get; set; }

    [MinLength(1, ErrorMessage = "Elegí al menos un espacio.")]
    public List<int> IdsEspacios { get; set; } = new();

    /// <summary>
    /// RN24 (29/11/2026): true para una actividad del gremio, que se anota como evento oficial. No
    /// tiene cliente, no se cobra, no lleva seña y queda confirmada. El nombre de la actividad va
    /// en TipoEvento, que en ese caso es obligatorio.
    /// </summary>
    public bool EventoOficial { get; set; }
}

/// <summary>Por qué se cancela una reserva (opcional): queda en el historial de cambios (RN31).</summary>
public class CancelacionDto
{
    [StringLength(200, ErrorMessage = "El motivo tiene como mucho 200 caracteres.")]
    [RegularExpression(Patron.TextoLibre, ErrorMessage = "El motivo: " + Patron.MensajeTextoLibre)]
    public string? Motivo { get; set; }
}

/// <summary>
/// Una fila del calendario. IdTurnoFijo dice de qué turno fijo es la semana (RN22). En un evento
/// oficial (RN24), Cliente trae «Evento oficial:» y el nombre de la actividad.
/// </summary>
public record ReservaResumenDto(int IdReserva, string Cliente, DateTime FechaHoraInicio, DateTime FechaHoraFin,
    EstadoReserva Estado, decimal MontoTotal, List<string> Espacios, int? IdTurnoFijo, bool EventoOficial);

public record ReservaEspacioDto(int IdEspacio, string Nombre, TipoEspacio Tipo);

/// <summary>Una reserva completa, con lo que falta pagar.</summary>
public record ReservaDetalleDto(
    int IdReserva,
    int? IdCliente,             // null en un evento oficial (RN24)
    string Cliente,             // «Apellido, Nombre», o «Evento oficial:» y el nombre de la actividad
    DateTime FechaHoraInicio,
    DateTime FechaHoraFin,
    bool LlevaDecoracion,       // RN17: ¿ingresan antes a decorar?
    DateTime? IngresoDecoracion,
    string? TipoEvento,
    int? CantidadInvitados,
    int? CantidadMesas,         // RN16
    int? SillasPorMesa,         // RN28: hasta 12
    string? DetalleArmado,
    int? IdTurnoFijo,           // RN22: de qué turno fijo es esta semana; null en las demás
    EstadoReserva Estado,
    DateTime FechaRegistro,
    string RegistradaPor,       // RN25: el usuario que la registró
    DateTime? VencePendiente,   // C12: hasta cuándo se puede dejar la seña (solo si está pendiente; no guarda el lugar, RN06)
    bool EventoOficial,         // RN24: actividad del gremio, sin cliente y sin cargo
    decimal MontoTotal,
    decimal SeniaRequerida,     // RN15: la seña mínima de sus espacios; 0 si es solo de canchas (RN20) o un evento oficial (RN24)
    decimal TotalPagado,
    decimal Saldo,
    List<ReservaEspacioDto> Espacios,
    List<PagoDto> Pagos);

/// <summary>Una reserva que choca con la que se quiere guardar (va en la respuesta de RN01).</summary>
public record ConflictoDto(int IdReserva, int IdEspacio, string Espacio, DateTime FechaHoraInicio,
    DateTime FechaHoraFin, EstadoReserva Estado);
