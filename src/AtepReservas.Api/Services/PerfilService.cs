using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// RN19: perfiles y permisos. Un perfil tiene los permisos que se le asignan (muchos a muchos,
/// tabla perfil_permiso), sin depender de una jerarquía. Los permisos los define el código
/// (Seguridad/Permisos.cs): acá solo se reparten.
/// </summary>
public class PerfilService
{
    private readonly AtepDbContext _db;
    private readonly UsuarioActual _actual;

    public PerfilService(AtepDbContext db, UsuarioActual actual)
    {
        _db = db;
        _actual = actual;
    }

    public async Task<List<PerfilDto>> ListarAsync() =>
        await _db.Perfiles.AsNoTracking()
            .OrderBy(p => p.IdPerfil)
            .Select(p => new PerfilDto(p.IdPerfil, p.Nombre, p.Descripcion,
                p.Permisos.Select(pp => pp.Permiso.Codigo).OrderBy(c => c).ToList(),
                p.Usuarios.Count))
            .ToListAsync();

    public async Task<List<PermisoDto>> ListarPermisosAsync() =>
        await _db.Permisos.AsNoTracking()
            .OrderBy(p => p.IdPermiso)
            .Select(p => new PermisoDto(p.IdPermiso, p.Codigo, p.Descripcion))
            .ToListAsync();

    public async Task<PerfilDto> CrearAsync(PerfilCrearDto dto)
    {
        var nombre = Texto.Limpio(dto.Nombre);
        if (await _db.Perfiles.AnyAsync(p => p.Nombre == nombre))
            throw new ReglaNegocioException("DUPLICADO", $"Ya existe el perfil «{nombre}».");
        var permisos = await BuscarPermisosAsync(dto.Permisos);

        var perfil = new Perfil
        {
            Nombre = nombre,
            Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim(),
        };
        foreach (var permiso in permisos)
            perfil.Permisos.Add(new PerfilPermiso { IdPermiso = permiso.IdPermiso });
        _db.Perfiles.Add(perfil);
        await _db.SaveChangesAsync();

        return await ObtenerAsync(perfil.IdPerfil);
    }

    /// <summary>Reemplaza los permisos del perfil por los de la lista. Vale desde el pedido siguiente.</summary>
    public async Task<PerfilDto> CambiarPermisosAsync(int id, PermisosDelPerfilDto dto)
    {
        var perfil = await _db.Perfiles.Include(p => p.Permisos).FirstOrDefaultAsync(p => p.IdPerfil == id)
            ?? throw new NoEncontradoException($"No existe el perfil {id}.");
        var permisos = await BuscarPermisosAsync(dto.Permisos);

        // Para que nadie se quede afuera: el perfil de quien hace el cambio no puede perder
        // el permiso de gestionar usuarios.
        var miPerfil = await _db.Usuarios.Where(u => u.IdUsuario == _actual.Id).Select(u => u.IdPerfil).FirstAsync();
        if (miPerfil == id && permisos.All(p => p.Codigo != Permisos.UsuariosGestionar))
            throw new ReglaNegocioException("PROPIO_PERFIL",
                $"No podés quitarle a tu propio perfil el permiso {Permisos.UsuariosGestionar}: nadie podría volver a dártelo.",
                StatusCodes.Status422UnprocessableEntity);

        // Se borran los que ya no van y se agregan los nuevos; los que siguen, quedan como están.
        var nuevos = permisos.Select(p => p.IdPermiso).ToHashSet();
        foreach (var asignado in perfil.Permisos.Where(pp => !nuevos.Contains(pp.IdPermiso)).ToList())
            _db.PerfilesPermisos.Remove(asignado);
        foreach (var idPermiso in nuevos.Where(idp => perfil.Permisos.All(pp => pp.IdPermiso != idp)))
            _db.PerfilesPermisos.Add(new PerfilPermiso { IdPerfil = id, IdPermiso = idPermiso });
        await _db.SaveChangesAsync();

        return await ObtenerAsync(id);
    }

    // ------------------------------------------------------------------ auxiliares

    private async Task<PerfilDto> ObtenerAsync(int id) =>
        (await ListarAsync()).First(p => p.IdPerfil == id);

    private async Task<List<Permiso>> BuscarPermisosAsync(List<string> codigos)
    {
        var buscados = codigos.Select(c => c.Trim().ToUpperInvariant()).Distinct().ToList();
        var permisos = await _db.Permisos.Where(p => buscados.Contains(p.Codigo)).ToListAsync();
        var inexistentes = buscados.Where(c => permisos.All(p => p.Codigo != c)).ToList();
        if (inexistentes.Count > 0)
            throw new ReglaNegocioException("PERMISO", $"No existen estos permisos: {string.Join(", ", inexistentes)}.",
                StatusCodes.Status422UnprocessableEntity);
        return permisos;
    }
}
