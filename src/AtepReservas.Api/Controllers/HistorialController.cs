using AtepReservas.Api.DTOs;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

/// <summary>
/// RN31: el historial de cambios. Solo se consulta: no hay POST, PUT ni DELETE, porque lo escribe la
/// API sola cada vez que se guarda algo, y la base no deja modificarlo ni borrarlo.
/// El de una reserva o un cliente lo ve cualquiera que haya iniciado sesión; la búsqueda en todo el
/// sistema pide el permiso HISTORIAL_CONSULTAR.
/// </summary>
[ApiController]
[Route("api")]
public class HistorialController : ControllerBase
{
    private readonly HistorialService _servicio;

    public HistorialController(HistorialService servicio)
    {
        _servicio = servicio;
    }

    /// <summary>GET /api/reservas/1/historial → todo lo que le pasó a la reserva, con quién y cuándo.</summary>
    [HttpGet("reservas/{idReserva:int}/historial")]
    public async Task<ActionResult<List<HistorialDto>>> DeReserva(int idReserva)
    {
        return await _servicio.DeReservaAsync(idReserva);
    }

    /// <summary>GET /api/clientes/1/historial → el alta del cliente y cada cambio de sus datos y su domicilio.</summary>
    [HttpGet("clientes/{idCliente:int}/historial")]
    public async Task<ActionResult<List<HistorialDto>>> DeCliente(int idCliente)
    {
        return await _servicio.DeClienteAsync(idCliente);
    }

    /// <summary>
    /// GET /api/historial?desde=2026-12-01&amp;hasta=2026-12-02&amp;idUsuario=2&amp;tabla=tarifa&amp;idRegistro=4&amp;limite=200
    /// → lo más nuevo primero. Todos los filtros son opcionales; soloSistema=true trae lo que hizo el
    /// sistema solo (vencimientos, renovaciones, bloqueos). Devuelve como mucho 500 filas.
    /// </summary>
    [Authorize(Policy = Permisos.HistorialConsultar)]
    [HttpGet("historial")]
    public async Task<ActionResult<List<HistorialDto>>> Buscar([FromQuery] DateTime? desde, [FromQuery] DateTime? hasta,
        [FromQuery] int? idUsuario, [FromQuery] bool? soloSistema, [FromQuery] string? tabla, [FromQuery] int? idRegistro,
        [FromQuery] int? limite)
    {
        return await _servicio.BuscarAsync(desde, hasta, idUsuario, soloSistema, tabla, idRegistro, limite);
    }
}
