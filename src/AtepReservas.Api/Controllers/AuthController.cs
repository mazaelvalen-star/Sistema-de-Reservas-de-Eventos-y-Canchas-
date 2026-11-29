using AtepReservas.Api.DTOs;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

/// <summary>
/// RN25: inicio de sesión. Es lo único de la API que se puede usar sin token.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AuthService _servicio;

    public AuthController(AuthService servicio)
    {
        _servicio = servicio;
    }

    /// <summary>
    /// POST /api/auth/login con { "nombreUsuario": "admin", "clave": "..." } → el token y los
    /// datos del usuario. Con usuario o clave incorrectos, 401.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<SesionDto>> IniciarSesion(LoginDto dto)
    {
        return await _servicio.IniciarSesionAsync(dto);
    }

    /// <summary>GET /api/auth/yo → quién inició sesión, con su perfil y sus permisos.</summary>
    [HttpGet("yo")]
    public async Task<ActionResult<UsuarioDto>> Yo()
    {
        return await _servicio.YoAsync();
    }

    /// <summary>PUT /api/auth/clave con { "claveActual": "...", "claveNueva": "..." } → 204.</summary>
    [HttpPut("clave")]
    public async Task<IActionResult> CambiarClave(CambioDeClaveDto dto)
    {
        await _servicio.CambiarClaveAsync(dto);
        return NoContent();
    }
}
