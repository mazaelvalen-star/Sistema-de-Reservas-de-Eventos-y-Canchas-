using AtepReservas.Api.DTOs;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

/// <summary>Usuarios del sistema. Todo pide el permiso USUARIOS_GESTIONAR (RN19).</summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(Policy = Permisos.UsuariosGestionar)]
public class UsuariosController : ControllerBase
{
    private readonly UsuarioService _servicio;

    public UsuariosController(UsuarioService servicio)
    {
        _servicio = servicio;
    }

    [HttpGet]
    public async Task<ActionResult<List<UsuarioDto>>> Listar()
    {
        return await _servicio.ListarAsync();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UsuarioDto>> Obtener(int id)
    {
        return await _servicio.ObtenerAsync(id);
    }

    /// <summary>POST /api/usuarios → 201. Le da un usuario a un empleado que todavía no tiene.</summary>
    [HttpPost]
    public async Task<ActionResult<UsuarioDto>> Crear(UsuarioCrearDto dto)
    {
        var creado = await _servicio.CrearAsync(dto);
        return CreatedAtAction(nameof(Obtener), new { id = creado.IdUsuario }, creado);
    }

    /// <summary>PUT /api/usuarios/3 con { "idPerfil": 2, "activo": true } → cambia el perfil o lo da de alta o de baja.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UsuarioDto>> Modificar(int id, UsuarioModificarDto dto)
    {
        return await _servicio.ModificarAsync(id, dto);
    }

    /// <summary>PUT /api/usuarios/3/clave con { "claveNueva": "..." } → 204. Para quien se olvidó la clave.</summary>
    [HttpPut("{id:int}/clave")]
    public async Task<IActionResult> CambiarClave(int id, ClaveNuevaDto dto)
    {
        await _servicio.CambiarClaveAsync(id, dto);
        return NoContent();
    }

    /// <summary>DELETE /api/usuarios/3 → 204. No lo borra: lo da de baja (RN26).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DarDeBaja(int id)
    {
        await _servicio.DarDeBajaAsync(id);
        return NoContent();
    }
}
