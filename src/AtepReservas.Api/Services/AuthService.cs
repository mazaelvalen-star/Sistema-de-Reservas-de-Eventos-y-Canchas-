using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// RN25: inicio de sesión. Quien usa el sistema entra con su usuario y su clave, y recibe un
/// token que manda en cada pedido. Con ese token la API sabe quién registra cada cosa.
/// </summary>
public class AuthService
{
    // El mismo mensaje si falla el usuario o la clave: así no se puede averiguar qué usuarios existen.
    private const string Incorrectos = "Usuario o clave incorrectos.";

    private readonly AtepDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly GeneradorDeToken _tokens;
    private readonly UsuarioActual _actual;

    public AuthService(AtepDbContext db, IPasswordHasher<Usuario> hasher, GeneradorDeToken tokens, UsuarioActual actual)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _actual = actual;
    }

    public async Task<SesionDto> IniciarSesionAsync(LoginDto dto)
    {
        // La base compara sin distinguir mayúsculas: "Admin" y "admin" son el mismo usuario.
        var nombre = dto.NombreUsuario.Trim();
        var usuario = await ConPermisos(_db.Usuarios).FirstOrDefaultAsync(u => u.NombreUsuario == nombre);

        // RN26: un usuario dado de baja, o cuyo empleado se dio de baja, no entra.
        if (usuario is null || !usuario.Activo || !usuario.Empleado.Activo)
            throw new NoAutorizadoException("CREDENCIALES", Incorrectos);

        // La clave no se guarda: se compara el hash de lo que escribió con el hash guardado.
        var resultado = _hasher.VerifyHashedPassword(usuario, usuario.ClaveHash, dto.Clave);
        if (resultado == PasswordVerificationResult.Failed)
            throw new NoAutorizadoException("CREDENCIALES", Incorrectos);
        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
            usuario.ClaveHash = _hasher.HashPassword(usuario, dto.Clave);   // se rehace con el formato nuevo

        usuario.UltimoIngreso = DateTime.Now;
        await _db.SaveChangesAsync();

        var (token, expira) = _tokens.Crear(usuario.IdUsuario, usuario.NombreUsuario, usuario.Perfil.Nombre);
        return new SesionDto(token, expira, UsuarioService.ADto(usuario));
    }

    /// <summary>Los datos de quien inició sesión, con lo que puede hacer.</summary>
    public async Task<UsuarioDto> YoAsync()
    {
        var usuario = await ConPermisos(_db.Usuarios.AsNoTracking()).FirstAsync(u => u.IdUsuario == _actual.Id);
        return UsuarioService.ADto(usuario);
    }

    /// <summary>Cada uno cambia su propia clave, sabiendo la actual.</summary>
    public async Task CambiarClaveAsync(CambioDeClaveDto dto)
    {
        var usuario = await _db.Usuarios.FirstAsync(u => u.IdUsuario == _actual.Id);
        if (_hasher.VerifyHashedPassword(usuario, usuario.ClaveHash, dto.ClaveActual) == PasswordVerificationResult.Failed)
            throw new ReglaNegocioException("CLAVE_ACTUAL", "La clave actual no es correcta.",
                StatusCodes.Status422UnprocessableEntity);

        usuario.ClaveHash = _hasher.HashPassword(usuario, dto.ClaveNueva);
        await _db.SaveChangesAsync();
    }

    private static IQueryable<Usuario> ConPermisos(IQueryable<Usuario> usuarios) => usuarios
        .Include(u => u.Empleado)
        .Include(u => u.Perfil).ThenInclude(p => p.Permisos).ThenInclude(pp => pp.Permiso);
}
