using AtepReservas.Api.Auditoria;
using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// Usuarios del sistema (RN25). Cada usuario es de un empleado y tiene un perfil (RN19).
/// Un usuario no se borra: se da de baja (RN26), porque quedó anotado en lo que registró.
/// </summary>
public class UsuarioService
{
    private readonly AtepDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly UsuarioActual _actual;
    private readonly RegistroDeCambios _registro;

    public UsuarioService(AtepDbContext db, IPasswordHasher<Usuario> hasher, UsuarioActual actual,
        RegistroDeCambios registro)
    {
        _db = db;
        _hasher = hasher;
        _actual = actual;
        _registro = registro;
    }

    public async Task<List<UsuarioDto>> ListarAsync()
    {
        var usuarios = await ConDatos(_db.Usuarios.AsNoTracking()).OrderBy(u => u.NombreUsuario).ToListAsync();
        return usuarios.Select(ADto).ToList();
    }

    public async Task<UsuarioDto> ObtenerAsync(int id) =>
        ADto(await ConDatos(_db.Usuarios.AsNoTracking()).FirstOrDefaultAsync(u => u.IdUsuario == id)
             ?? throw new NoEncontradoException($"No existe el usuario {id}."));

    /// <summary>
    /// Le da un usuario a un empleado. Un empleado tiene como mucho uno. RN29: la clave inicial la
    /// conoce el administrador que la puso, así que el usuario la tiene que cambiar al entrar.
    /// </summary>
    public async Task<UsuarioDto> CrearAsync(UsuarioCrearDto dto)
    {
        var empleado = await _db.Empleados.Include(e => e.Usuario).FirstOrDefaultAsync(e => e.IdEmpleado == dto.IdEmpleado)
            ?? throw new NoEncontradoException($"No existe el empleado {dto.IdEmpleado}.");
        if (!empleado.Activo)
            throw new ReglaNegocioException("RN26", $"{empleado.Nombre} {empleado.Apellido} está dado de baja: no puede tener usuario.",
                StatusCodes.Status422UnprocessableEntity);
        if (empleado.Usuario is not null)
            throw new ReglaNegocioException("DUPLICADO",
                $"{empleado.Nombre} {empleado.Apellido} ya tiene el usuario «{empleado.Usuario.NombreUsuario}».");
        await ValidarPerfilAsync(dto.IdPerfil);

        var nombre = dto.NombreUsuario.Trim();
        if (await _db.Usuarios.AnyAsync(u => u.NombreUsuario == nombre))
            throw new ReglaNegocioException("DUPLICADO", $"Ya existe el usuario «{nombre}».");

        var usuario = new Usuario
        {
            IdEmpleado = empleado.IdEmpleado,
            IdPerfil = dto.IdPerfil,
            NombreUsuario = nombre,
            Activo = true,
            DebeCambiarClave = true,
            FechaAlta = DateTime.Now,
        };
        usuario.ClaveHash = _hasher.HashPassword(usuario, dto.Clave);   // nunca la clave en texto plano
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();

        return await ObtenerAsync(usuario.IdUsuario);
    }

    /// <summary>Cambia el perfil de un usuario, o lo da de alta o de baja.</summary>
    public async Task<UsuarioDto> ModificarAsync(int id, UsuarioModificarDto dto)
    {
        var usuario = await _db.Usuarios.Include(u => u.Empleado).FirstOrDefaultAsync(u => u.IdUsuario == id)
            ?? throw new NoEncontradoException($"No existe el usuario {id}.");
        // Para que nadie se deje afuera solo: el cambio sobre uno mismo lo hace otro usuario.
        if (id == _actual.Id && (dto.IdPerfil != usuario.IdPerfil || !dto.Activo))
            throw new ReglaNegocioException("PROPIO_USUARIO",
                "No podés cambiar tu propio perfil ni darte de baja: pedíselo a otro usuario que gestione usuarios.",
                StatusCodes.Status422UnprocessableEntity);
        await ValidarPerfilAsync(dto.IdPerfil);
        if (dto.Activo && !usuario.Empleado.Activo)
            throw new ReglaNegocioException("RN26", "El empleado está dado de baja: primero hay que darlo de alta.",
                StatusCodes.Status422UnprocessableEntity);

        usuario.IdPerfil = dto.IdPerfil;
        usuario.Activo = dto.Activo;
        await _db.SaveChangesAsync();

        return await ObtenerAsync(id);
    }

    /// <summary>
    /// RN29: un administrador le pone una clave temporal a un usuario que se la olvidó y no tiene
    /// email para recuperarla, o que quedó bloqueado (RN30). Como el administrador la conoce, el
    /// usuario la tiene que cambiar al entrar. Los códigos de recuperación que tuviera pendientes
    /// dejan de valer, y el bloqueo se levanta.
    /// </summary>
    public async Task CambiarClaveAsync(int id, ClaveNuevaDto dto)
    {
        var usuario = await _db.Usuarios.FindAsync(id)
            ?? throw new NoEncontradoException($"No existe el usuario {id}.");
        if (id == _actual.Id)
            throw new ReglaNegocioException("PROPIO_USUARIO",
                "Tu propia clave la cambiás desde Mi cuenta, con la clave actual.",
                StatusCodes.Status422UnprocessableEntity);

        usuario.ClaveHash = _hasher.HashPassword(usuario, dto.ClaveNueva);
        usuario.DebeCambiarClave = true;
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        var ahora = DateTime.Now;
        foreach (var codigo in await _db.RecuperacionesClave.Where(r => r.IdUsuario == id && !r.Usado && r.Vence > ahora).ToListAsync())
            codigo.Vence = ahora;

        using (_registro.ConMotivo($"Clave temporal para «{usuario.NombreUsuario}», puesta por un administrador"))
            await _db.SaveChangesAsync();
    }

    /// <summary>SUPUESTO RN26: el usuario no se borra; queda dado de baja y ya no puede entrar.</summary>
    public async Task DarDeBajaAsync(int id)
    {
        var usuario = await _db.Usuarios.FindAsync(id)
            ?? throw new NoEncontradoException($"No existe el usuario {id}.");
        if (id == _actual.Id)
            throw new ReglaNegocioException("PROPIO_USUARIO", "No podés darte de baja a vos mismo.",
                StatusCodes.Status422UnprocessableEntity);
        if (!usuario.Activo)
            throw new ReglaNegocioException("ESTADO", $"El usuario «{usuario.NombreUsuario}» ya está dado de baja.");

        usuario.Activo = false;
        await _db.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ auxiliares

    private async Task ValidarPerfilAsync(int idPerfil)
    {
        if (!await _db.Perfiles.AnyAsync(p => p.IdPerfil == idPerfil))
            throw new NoEncontradoException($"No existe el perfil {idPerfil}.");
    }

    private static IQueryable<Usuario> ConDatos(IQueryable<Usuario> usuarios) => usuarios
        .Include(u => u.Empleado)
        .Include(u => u.Perfil).ThenInclude(p => p.Permisos).ThenInclude(pp => pp.Permiso);

    /// <summary>Necesita el empleado, el perfil y sus permisos cargados (ConDatos).</summary>
    public static UsuarioDto ADto(Usuario u) => new(
        u.IdUsuario,
        u.NombreUsuario,
        u.IdEmpleado,
        $"{u.Empleado.Apellido}, {u.Empleado.Nombre}",
        u.IdPerfil,
        u.Perfil.Nombre,
        u.Activo,
        u.FechaAlta,
        u.UltimoIngreso,
        u.Perfil.Permisos.Select(pp => pp.Permiso.Codigo).OrderBy(c => c).ToList(),
        u.DebeCambiarClave,
        u.BloqueadoHasta > DateTime.Now ? u.BloqueadoHasta : null,
        !string.IsNullOrEmpty(u.Empleado.Email));
}
