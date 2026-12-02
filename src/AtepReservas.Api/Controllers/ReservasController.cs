using AtepReservas.Api.DTOs;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

[ApiController]
[Route("api/reservas")]
public class ReservasController : ControllerBase
{
    private readonly ReservaService _servicio;
    private readonly UsuarioActual _usuario;

    public ReservasController(ReservaService servicio, UsuarioActual usuario)
    {
        _servicio = servicio;
        _usuario = usuario;
    }

    /// <summary>
    /// Calendario. GET /api/reservas?desde=2027-03-01&amp;hasta=2027-04-01&amp;idEspacio=1&amp;estado=Confirmada
    /// (todos los filtros son opcionales; idTurnoFijo trae las semanas de un turno fijo)
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<ReservaResumenDto>>> Listar(
        [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta,
        [FromQuery] int? idEspacio, [FromQuery] int? idCliente, [FromQuery] EstadoReserva? estado,
        [FromQuery] int? idTurnoFijo)
    {
        return await _servicio.ListarAsync(desde, hasta, idEspacio, idCliente, estado, idTurnoFijo);
    }

    /// <summary>GET /api/reservas/1 → la reserva con sus espacios, pagos, seña y saldo.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReservaDetalleDto>> Obtener(int id)
    {
        return await _servicio.ObtenerAsync(id);
    }

    /// <summary>
    /// POST /api/reservas → 201, o 409 si se superpone (RN01) con alternativas libres.
    /// RN33 (01/12/2026): un evento oficial del gremio no se cobra, así que además pide el permiso
    /// EVENTOS_OFICIALES. Sin él, cualquiera podría anotar una fiesta como «del gremio» y cobrarla
    /// por afuera.
    /// </summary>
    [Authorize(Policy = Permisos.ReservasGestionar)]
    [HttpPost]
    public async Task<ActionResult<ReservaDetalleDto>> Crear(ReservaCrearDto dto)
    {
        if (dto.EventoOficial)
            _usuario.Exigir(Permisos.EventosOficiales);
        var creada = await _servicio.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creada.IdReserva }, creada);
    }

    /// <summary>PUT /api/reservas/1 → cambia horario y datos del evento.</summary>
    [Authorize(Policy = Permisos.ReservasGestionar)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ReservaDetalleDto>> Modificar(int id, ReservaModificarDto dto)
    {
        return await _servicio.ModificarAsync(id, dto);
    }

    /// <summary>
    /// DELETE /api/reservas/1?motivo=... → cancela (RN10): no la borra, la pasa a Cancelada. También
    /// sirve para la semana de un turno fijo en la que avisan que no van (RN22). El motivo es
    /// opcional y queda en el historial de la reserva con quién la canceló (RN31).
    /// </summary>
    [Authorize(Policy = Permisos.ReservasGestionar)]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ReservaDetalleDto>> Cancelar(int id, [FromQuery] CancelacionDto cancelacion)
    {
        return await _servicio.CancelarAsync(id, cancelacion.Motivo);
    }
}
