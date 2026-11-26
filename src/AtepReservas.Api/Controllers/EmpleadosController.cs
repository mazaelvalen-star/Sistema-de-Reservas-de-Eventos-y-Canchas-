using AtepReservas.Api.DTOs;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

/// <summary>Empleados del complejo. Todo pide el permiso USUARIOS_GESTIONAR (RN19).</summary>
[ApiController]
[Route("api/empleados")]
[Authorize(Policy = Permisos.UsuariosGestionar)]
public class EmpleadosController : ControllerBase
{
    private readonly EmpleadoService _servicio;

    public EmpleadosController(EmpleadoService servicio)
    {
        _servicio = servicio;
    }

    /// <summary>GET /api/empleados?activos=true → el filtro es opcional.</summary>
    [HttpGet]
    public async Task<ActionResult<List<EmpleadoDto>>> Listar([FromQuery] bool? activos)
    {
        return await _servicio.ListarAsync(activos);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EmpleadoDto>> Obtener(int id)
    {
        return await _servicio.ObtenerAsync(id);
    }

    [HttpPost]
    public async Task<ActionResult<EmpleadoDto>> Crear(EmpleadoGuardarDto dto)
    {
        var creado = await _servicio.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdEmpleado }, creado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<EmpleadoDto>> Modificar(int id, EmpleadoGuardarDto dto)
    {
        return await _servicio.ModificarAsync(id, dto);
    }

    /// <summary>DELETE /api/empleados/3 → 204. No lo borra: lo da de baja, y a su usuario también (RN26).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DarDeBaja(int id)
    {
        await _servicio.DarDeBajaAsync(id);
        return NoContent();
    }
}
