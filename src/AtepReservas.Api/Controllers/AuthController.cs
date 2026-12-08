using AtepReservas.Api.DTOs;
using AtepReservas.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AtepReservas.Api.Controllers;

/// <summary>
/// RN25: inicio de sesión. Es lo único de la API que se puede usar sin token, junto con la
/// recuperación de la clave olvidada (RN29).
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

    /// <summary>
    /// PUT /api/auth/clave con { "claveActual": "...", "claveNueva": "..." } → 204. Con esto también
    /// se reemplaza la clave temporal que puso el administrador (RN29).
    /// </summary>
    [HttpPut("clave")]
    public async Task<IActionResult> CambiarClave(CambioDeClaveDto dto)
    {
        await _servicio.CambiarClaveAsync(dto);
        return NoContent();
    }

    /// <summary>
    /// RN29: POST /api/auth/recuperar con { "nombreUsuario": "admin" } → 202. Si el usuario tiene
    /// email, le llega un código de 6 números. La respuesta es la misma exista o no el usuario.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("recuperar")]
    public async Task<ActionResult<MensajeDto>> Recuperar(RecuperarClaveDto dto)
    {
        return Accepted(await _servicio.SolicitarRecuperacionAsync(dto));
    }

    /// <summary>
    /// RN29: POST /api/auth/recuperar/confirmar con { "nombreUsuario", "codigo", "claveNueva" } → 204.
    /// Con un código equivocado, vencido o ya usado, 422 con la regla CODIGO.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("recuperar/confirmar")]
    public async Task<IActionResult> ConfirmarRecuperacion(ConfirmarRecuperacionDto dto)
    {
        await _servicio.ConfirmarRecuperacionAsync(dto);
        return NoContent();
    }
}
