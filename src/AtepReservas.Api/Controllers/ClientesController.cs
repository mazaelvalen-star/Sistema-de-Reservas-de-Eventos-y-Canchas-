using AtepReservas.Api.DTOs;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

[ApiController]
[Route("api/clientes")]
public class ClientesController : ControllerBase
{
    private readonly ClienteService _servicio;

    public ClientesController(ClienteService servicio)
    {
        _servicio = servicio;
    }

    /// <summary>
    /// GET /api/clientes?dni=30111222 · GET /api/clientes?buscar=gomez · GET /api/clientes?activos=true
    /// (los filtros son opcionales; activos=false trae solo los dados de baja)
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<ClienteDto>>> Listar([FromQuery] string? dni, [FromQuery] string? buscar,
        [FromQuery] bool? activos)
    {
        return await _servicio.ListarAsync(dni, buscar, activos);
    }

    /// <summary>GET /api/clientes/1 → el cliente con su domicilio. Sus reservas: GET /api/reservas?idCliente=1</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClienteDto>> Obtener(int id)
    {
        return await _servicio.ObtenerAsync(id);
    }

    /// <summary>POST /api/clientes → 201. Da 409 si el DNI ya existe y 400 si es afiliado sin número (RN08).</summary>
    [Authorize(Policy = Permisos.ClientesGestionar)]
    [HttpPost]
    public async Task<ActionResult<ClienteDto>> Crear(ClienteGuardarDto dto)
    {
        var creado = await _servicio.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdCliente }, creado);
    }

    /// <summary>
    /// PUT /api/clientes/1 → reemplaza los datos del cliente y de su domicilio. Con "activo": false lo
    /// da de baja, y con true lo vuelve a dar de alta (RN11).
    /// </summary>
    [Authorize(Policy = Permisos.ClientesGestionar)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ClienteDto>> Modificar(int id, ClienteGuardarDto dto)
    {
        return await _servicio.ModificarAsync(id, dto);
    }

    /// <summary>
    /// DELETE /api/clientes/1 → 204. RN11 (cátedra, 01/12/2026): no lo borra, lo da de baja, y conserva
    /// sus reservas y su historial. 409 si tiene reservas o turnos fijos por delante.
    /// </summary>
    [Authorize(Policy = Permisos.ClientesGestionar)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DarDeBaja(int id)
    {
        await _servicio.DarDeBajaAsync(id);
        return NoContent();
    }
}
