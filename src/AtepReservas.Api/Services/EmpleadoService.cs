using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// Empleados del complejo. Sigue el patrón de ClienteService: cada empleado tiene su domicilio
/// en otra tabla, y los dos se guardan juntos (S6). Un empleado no se borra: se da de baja (RN26).
/// Guarda su fecha de alta (cátedra, 01/12/2026) y su email, adonde le llega el código si se
/// olvida la clave (RN29).
/// </summary>
public class EmpleadoService
{
    private readonly AtepDbContext _db;
    private readonly UsuarioActual _actual;

    public EmpleadoService(AtepDbContext db, UsuarioActual actual)
    {
        _db = db;
        _actual = actual;
    }

    public async Task<List<EmpleadoDto>> ListarAsync(bool? activos)
    {
        IQueryable<Empleado> consulta = _db.Empleados.AsNoTracking().Include(e => e.Domicilio).Include(e => e.Usuario);
        if (activos is not null)
            consulta = consulta.Where(e => e.Activo == activos.Value);

        var empleados = await consulta.OrderBy(e => e.Apellido).ThenBy(e => e.Nombre).ToListAsync();
        return empleados.Select(ADto).ToList();
    }

    public async Task<EmpleadoDto> ObtenerAsync(int id) => ADto(await BuscarAsync(id));

    public async Task<EmpleadoDto> CrearAsync(EmpleadoGuardarDto dto)
    {
        await ValidarDniLibreAsync(dto.Dni, idActual: null);

        // Desde el DER v9 el domicilio dice de quién es: TipoTitular = Empleado y su id en id_empleado.
        var empleado = new Empleado
        {
            Domicilio = new Domicilio { TipoTitular = TipoTitular.Empleado },
            Activo = true,
            FechaAlta = DateTime.Now,
        };
        CopiarDatos(dto, empleado);
        _db.Empleados.Add(empleado);
        await _db.SaveChangesAsync();   // el empleado y su domicilio, en una sola transacción

        return ADto(empleado);
    }

    /// <summary>Cambia los datos y el domicilio. Con Activo en false lo da de baja; en true, lo da de alta.</summary>
    public async Task<EmpleadoDto> ModificarAsync(int id, EmpleadoGuardarDto dto)
    {
        var empleado = await BuscarAsync(id);
        await ValidarDniLibreAsync(dto.Dni, idActual: id);

        CopiarDatos(dto, empleado);
        if (!dto.Activo && empleado.Activo)
            DarDeBaja(empleado);
        else if (dto.Activo)
            empleado.Activo = true;   // su usuario sigue dado de baja hasta que lo activen (PUT /api/usuarios/{id})
        await _db.SaveChangesAsync();

        return ADto(empleado);
    }

    /// <summary>SUPUESTO RN26: no se borra. Queda dado de baja, y su usuario también, así ya no puede entrar.</summary>
    public async Task DarDeBajaAsync(int id)
    {
        var empleado = await BuscarAsync(id);
        if (!empleado.Activo)
            throw new ReglaNegocioException("ESTADO", $"{empleado.Nombre} {empleado.Apellido} ya está dado de baja.");

        DarDeBaja(empleado);
        await _db.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ auxiliares

    private void DarDeBaja(Empleado empleado)
    {
        if (empleado.Usuario is not null && empleado.Usuario.IdUsuario == _actual.Id)
            throw new ReglaNegocioException("PROPIO_USUARIO", "No podés darte de baja a vos mismo.",
                StatusCodes.Status422UnprocessableEntity);

        empleado.Activo = false;
        if (empleado.Usuario is not null)
            empleado.Usuario.Activo = false;
    }

    private async Task<Empleado> BuscarAsync(int id)
    {
        return await _db.Empleados
                .Include(e => e.Domicilio)
                .Include(e => e.Usuario)
                .FirstOrDefaultAsync(e => e.IdEmpleado == id)
            ?? throw new NoEncontradoException($"No existe el empleado {id}.");
    }

    private async Task ValidarDniLibreAsync(string dni, int? idActual)
    {
        if (await _db.Empleados.AnyAsync(e => e.Dni == dni && e.IdEmpleado != idActual))
            throw new ReglaNegocioException("DUPLICADO", $"Ya existe un empleado con el DNI {dni}.");
    }

    private static void CopiarDatos(EmpleadoGuardarDto dto, Empleado empleado)
    {
        empleado.Dni = dto.Dni;
        empleado.Nombre = Texto.Limpio(dto.Nombre);
        empleado.Apellido = Texto.Limpio(dto.Apellido);
        empleado.Telefono = Texto.LimpioONull(dto.Telefono);
        empleado.Email = Texto.LimpioONull(dto.Email);
        empleado.Cargo = Texto.Limpio(dto.Cargo);
        ClienteService.CopiarDomicilio(dto.Domicilio!, empleado.Domicilio);   // [Required] ya garantizó que viene
    }

    private static EmpleadoDto ADto(Empleado e) => new(
        e.IdEmpleado, e.Dni, e.Nombre, e.Apellido, e.Telefono, e.Email, e.Cargo, e.Activo, e.FechaAlta,
        e.Usuario?.NombreUsuario, ClienteService.DomicilioADto(e.Domicilio));
}
