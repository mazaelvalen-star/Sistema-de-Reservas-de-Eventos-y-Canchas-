using System.Text.Json;
using AtepReservas.Api.Models;

namespace AtepReservas.Api.DTOs;

/// <summary>Un campo que cambió: su columna y los valores de antes y de después, tal como se guardaron.</summary>
public record CambioDto(string Campo, JsonElement? Antes, JsonElement? Despues);

/// <summary>
/// RN31: una fila del historial de cambios. Usuario es el nombre de usuario de quien lo hizo, o
/// «Sistema» si lo hizo el sistema solo (por ejemplo, una reserva que venció).
/// </summary>
public record HistorialDto(long IdHistorial, DateTime FechaHora, int? IdUsuario, string Usuario, string? Empleado,
    string Tabla, int IdRegistro, int? IdReserva, AccionHistorial Accion, List<CambioDto> Cambios, string? Motivo);
