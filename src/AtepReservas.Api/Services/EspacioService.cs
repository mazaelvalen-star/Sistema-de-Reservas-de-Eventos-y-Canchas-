using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// Lógica de los espacios. Es el ejemplo completo para copiar en Clientes, Tarifas y Tipos de pago:
/// el controller recibe el pedido, el service valida y guarda, y devuelve DTOs (nunca entidades).
/// </summary>
public class EspacioService
{
    private readonly AtepDbContext _db;
    private readonly TurnoFijoService _turnos;

    // Inyección de dependencias: ASP.NET crea el DbContext y nos lo pasa (ver Program.cs).
    public EspacioService(AtepDbContext db, TurnoFijoService turnos)
    {
        _db = db;
        _turnos = turnos;
    }

    public async Task<List<EspacioDto>> ListarAsync(TipoEspacio? tipo, bool soloHabilitados)
    {
        // AsNoTracking: solo vamos a leer, así que EF no necesita seguir cambios.
        IQueryable<Espacio> consulta = _db.Espacios.AsNoTracking();

        // Los filtros se van sumando y EF arma un único SELECT con todos los WHERE.
        // Nada se ejecuta en MySQL hasta el ToListAsync().
        if (tipo is not null)
            consulta = consulta.Where(e => e.Tipo == tipo.Value);
        if (soloHabilitados)
            consulta = consulta.Where(e => e.Habilitado);

        var espacios = await consulta.OrderBy(e => e.Nombre).ToListAsync();
        return espacios.Select(ADto).ToList();
    }

    public async Task<EspacioDto> ObtenerAsync(int id)
    {
        var espacio = await BuscarAsync(id);
        return ADto(espacio);
    }

    public async Task<EspacioDto> CrearAsync(EspacioGuardarDto dto)
    {
        ValidarSenia(dto);
        await ValidarNombreLibreAsync(dto.Nombre, idActual: null);

        var espacio = new Espacio();
        CopiarDatos(dto, espacio);
        _db.Espacios.Add(espacio);
        await _db.SaveChangesAsync();   // recién acá se ejecuta el INSERT; MySQL completa IdEspacio

        return ADto(espacio);
    }

    public async Task<EspacioDto> ModificarAsync(int id, EspacioGuardarDto dto)
    {
        ValidarSenia(dto);
        var espacio = await BuscarAsync(id);
        await ValidarNombreLibreAsync(dto.Nombre, idActual: id);

        CopiarDatos(dto, espacio);
        await _db.SaveChangesAsync();   // EF compara con lo que leyó y arma el UPDATE solo con lo que cambió

        return ADto(espacio);
    }

    /// <summary>
    /// Baja lógica: el espacio deja de ofrecerse, pero se conserva con sus tarifas y su historial
    /// de reservas. Para volver a habilitarlo se usa el PUT con "habilitado": true.
    /// </summary>
    public async Task DeshabilitarAsync(int id)
    {
        var espacio = await BuscarAsync(id);
        espacio.Habilitado = false;
        await _db.SaveChangesAsync();
    }

    /// <summary>Espacios habilitados sin ninguna reserva vigente en ese horario (usa la misma regla que RN01).</summary>
    public async Task<List<EspacioDto>> ListarDisponiblesAsync(DateTime inicio, DateTime fin, TipoEspacio? tipo)
    {
        if (fin <= inicio)
            throw new ReglaNegocioException("HORARIO", "El fin tiene que ser posterior al inicio.",
                StatusCodes.Status400BadRequest);

        // Los turnos fijos tienen que tener creadas sus semanas (RN22).
        await _turnos.ExtenderAsync();

        // Esta consulta no se ejecuta sola: queda como subconsulta (NOT IN) del SELECT de abajo.
        // Ocupan solo las reservas confirmadas (RN06), desde el ingreso para decorar (RN17).
        var idsOcupados = _db.ReservasEspacios
            .QueOcupan(inicio, fin)
            .Select(re => re.IdEspacio);

        IQueryable<Espacio> consulta = _db.Espacios.AsNoTracking()
            .Where(e => e.Habilitado && !idsOcupados.Contains(e.IdEspacio));
        if (tipo is not null)
            consulta = consulta.Where(e => e.Tipo == tipo.Value);

        var espacios = await consulta.OrderBy(e => e.Nombre).ToListAsync();
        return espacios.Select(ADto).ToList();
    }

    // ------------------------------------------------------------------ auxiliares

    private async Task<Espacio> BuscarAsync(int id)
    {
        return await _db.Espacios.FindAsync(id)
            ?? throw new NoEncontradoException($"No existe el espacio {id}.");
    }

    private async Task ValidarNombreLibreAsync(string nombre, int? idActual)
    {
        // La base compara sin distinguir mayúsculas ni tildes: "Salon" choca con "Salón".
        nombre = Texto.Limpio(nombre);
        var repetido = await _db.Espacios.AnyAsync(e => e.Nombre == nombre && e.IdEspacio != idActual);
        if (repetido)
            throw new ReglaNegocioException("DUPLICADO", $"Ya existe un espacio llamado «{nombre}».");
    }

    /// <summary>
    /// RN15 (29/11/2026): cada espacio tiene su seña mínima, según su valor; sin ella no se podría
    /// reservar (RN06). RN20: las canchas no llevan seña, así que no tienen.
    /// </summary>
    private static void ValidarSenia(EspacioGuardarDto dto)
    {
        if (dto.Tipo == TipoEspacio.Cancha && dto.SeniaMinima is not null)
            throw new ReglaNegocioException("RN20",
                "Las canchas no llevan seña: dejá la seña mínima vacía.",
                StatusCodes.Status422UnprocessableEntity);
        if (dto.Tipo != TipoEspacio.Cancha && dto.SeniaMinima is null)
            throw new ReglaNegocioException("RN15",
                "Indicá la seña mínima del espacio: es lo mínimo que hay que dejar para reservarlo.",
                StatusCodes.Status400BadRequest);
    }

    private static void CopiarDatos(EspacioGuardarDto dto, Espacio espacio)
    {
        espacio.Nombre = Texto.Limpio(dto.Nombre);
        espacio.Tipo = dto.Tipo!.Value;   // [Required] ya garantizó que viene
        espacio.Descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim();
        espacio.Capacidad = dto.Capacidad;
        espacio.Habilitado = dto.Habilitado;
        espacio.SeniaMinima = dto.SeniaMinima;
    }

    private static EspacioDto ADto(Espacio e) =>
        new(e.IdEspacio, e.Nombre, e.Tipo, e.Descripcion, e.Capacidad, e.Habilitado, e.SeniaMinima);
}
