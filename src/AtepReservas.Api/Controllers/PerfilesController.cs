using AtepReservas.Api.DTOs;
using AtepReservas.Api.Seguridad;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

/// <summary>Perfiles y permisos (RN19). Todo pide el permiso USUARIOS_GESTIONAR.</summary>
[ApiController]
[Route("api")]
[Authorize(Policy = Permisos.UsuariosGestionar)]
public class PerfilesController : ControllerBase
{
    private readonly PerfilService _servicio;

    public PerfilesController(PerfilService servicio)
    {
        _servicio = servicio;
    }

    /// <summary>GET /api/perfiles → cada perfil con sus permisos y cuántos usuarios lo tienen.</summary>
    [HttpGet("perfiles")]
    public async Task<ActionResult<List<PerfilDto>>> Listar()
    {
        return await _servicio.ListarAsync();
    }

    /// <summary>POST /api/perfiles con { "nombre": "...", "permisos": ["RESERVAS_GESTIONAR"] } → 201.</summary>
    [HttpPost("perfiles")]
    public async Task<ActionResult<PerfilDto>> Crear(PerfilCrearDto dto)
    {
        var creado = await _servicio.CrearAsync(dto);
        return Created($"/api/perfiles/{creado.IdPerfil}", creado);
    }

    /// <summary>PUT /api/perfiles/2/permisos con { "permisos": [...] } → reemplaza los permisos del perfil.</summary>
    [HttpPut("perfiles/{id:int}/permisos")]
    public async Task<ActionResult<PerfilDto>> CambiarPermisos(int id, PermisosDelPerfilDto dto)
    {
        return await _servicio.CambiarPermisosAsync(id, dto);
    }

    /// <summary>GET /api/permisos → los permisos que existen, para elegir al armar un perfil.</summary>
    [HttpGet("permisos")]
    public async Task<ActionResult<List<PermisoDto>>> ListarPermisos()
    {
        return await _servicio.ListarPermisosAsync();
    }
}
