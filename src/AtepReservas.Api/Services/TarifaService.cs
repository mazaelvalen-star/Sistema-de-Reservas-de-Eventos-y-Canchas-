using System.Data;
using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// Precios del complejo.
/// S3 (confirmado): hay un solo precio vigente por espacio y condición (afiliado o no afiliado),
/// que no cambia por día ni por horario. Por eso una tarifa no se pide por su id, sino por el
/// espacio y la condición. En las canchas, el monto es el precio de una hora (RN07).
/// SUPUESTO RN27: cuando el precio cambia, el anterior no se pisa: queda en el historial con las fechas en
/// que valió. La tarifa vigente es la que tiene FechaHasta en null.
/// </summary>
public class TarifaService
{
    private readonly AtepDbContext _db;
    private readonly ReservaService _reservas;
    private readonly UsuarioActual _usuario;

    public TarifaService(AtepDbContext db, ReservaService reservas, UsuarioActual usuario)
    {
        _db = db;
        _reservas = reservas;
        _usuario = usuario;
    }

    /// <summary>Lista de precios vigentes de todo el complejo, ordenada por espacio.</summary>
    public async Task<List<TarifaDto>> ListarAsync(CondicionTarifaria? condicion)
    {
        IQueryable<Tarifa> consulta = ConDatos().Where(t => t.FechaHasta == null);
        if (condicion is not null)
            consulta = consulta.Where(t => t.Condicion == condicion.Value);

        var tarifas = await consulta.OrderBy(t => t.Espacio.Nombre).ThenBy(t => t.Condicion).ToListAsync();
        return tarifas.Select(ADto).ToList();
    }

    /// <summary>Las tarifas vigentes de un espacio: como mucho dos, una por condición.</summary>
    public async Task<List<TarifaDto>> ListarPorEspacioAsync(int idEspacio)
    {
        await BuscarEspacioAsync(idEspacio);   // si el espacio no existe, 404 en vez de una lista vacía

        var tarifas = await ConDatos()
            .Where(t => t.IdEspacio == idEspacio && t.FechaHasta == null)
            .OrderBy(t => t.Condicion)
            .ToListAsync();
        return tarifas.Select(ADto).ToList();
    }

    /// <summary>RN27: todos los precios que tuvo un espacio, del más nuevo al más viejo.</summary>
    public async Task<List<TarifaDto>> HistorialAsync(int idEspacio, CondicionTarifaria? condicion)
    {
        await BuscarEspacioAsync(idEspacio);

        var consulta = ConDatos().Where(t => t.IdEspacio == idEspacio);
        if (condicion is not null)
            consulta = consulta.Where(t => t.Condicion == condicion.Value);
        var tarifas = await consulta.OrderBy(t => t.Condicion).ThenByDescending(t => t.FechaDesde).ToListAsync();
        return tarifas.Select(ADto).ToList();
    }

    /// <summary>
    /// Define el precio de un espacio para una condición, desde hoy (RN27): el precio vigente pasa
    /// al historial (vale hasta ayer) y se agrega el nuevo. Si el vigente empezó hoy, se corrige
    /// ese mismo, porque nunca llegó a valer un día entero.
    /// RN21: las reservas que todavía no están pagadas del todo pasan al precio nuevo; las pagadas
    /// del todo conservan el suyo.
    /// </summary>
    public async Task<TarifaDto> GuardarAsync(int idEspacio, CondicionTarifaria condicion, decimal monto)
    {
        // RN12: solo los perfiles con el permiso TARIFAS_GESTIONAR llegan hasta acá (TarifasController).
        await BuscarEspacioAsync(idEspacio);
        var hoy = DateOnly.FromDateTime(DateTime.Now);

        await using (var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted))
        {
            await BloquearEspacioAsync(idEspacio);   // dos cambios simultáneos del mismo precio, uno por vez
            var vigente = await VigenteAsync(idEspacio, condicion);

            if (vigente is not null && vigente.FechaDesde == hoy)
            {
                vigente.Monto = monto;                         // corrección del mismo día
                vigente.IdUsuarioRegistro = _usuario.Id;
            }
            else
            {
                if (vigente is not null)
                {
                    vigente.FechaHasta = hoy.AddDays(-1);      // pasa al historial
                    // Se guarda antes de agregar el nuevo: la base admite una sola tarifa vigente
                    // por espacio y condición (uq_tarifa_vigente).
                    await _db.SaveChangesAsync();
                }
                _db.Tarifas.Add(new Tarifa
                {
                    IdEspacio = idEspacio,
                    Condicion = condicion,
                    Monto = monto,
                    FechaDesde = hoy,
                    IdUsuarioRegistro = _usuario.Id,
                });
            }

            await _db.SaveChangesAsync();
            await transaccion.CommitAsync();
        }

        await _reservas.ActualizarMontosAsync(idEspacio, condicion);   // RN21

        var guardada = await ConDatos().FirstAsync(t => t.IdEspacio == idEspacio && t.Condicion == condicion
                                                         && t.FechaHasta == null);
        return ADto(guardada);
    }

    /// <summary>
    /// Quita el precio vigente: queda en el historial, valiendo hasta ayer. Desde hoy el espacio no
    /// se puede reservar para esa condición (RN07). Si había empezado hoy, se borra, porque nunca
    /// llegó a valer un día entero.
    /// </summary>
    public async Task EliminarAsync(int idEspacio, CondicionTarifaria condicion)
    {
        var espacio = await BuscarEspacioAsync(idEspacio);
        var hoy = DateOnly.FromDateTime(DateTime.Now);

        var vigente = await VigenteAsync(idEspacio, condicion)
            ?? throw new NoEncontradoException($"«{espacio.Nombre}» no tiene tarifa vigente para {condicion}.");

        if (vigente.FechaDesde == hoy)
            _db.Tarifas.Remove(vigente);
        else
            vigente.FechaHasta = hoy.AddDays(-1);
        await _db.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ auxiliares

    private IQueryable<Tarifa> ConDatos() =>
        _db.Tarifas.AsNoTracking().Include(t => t.Espacio).Include(t => t.UsuarioRegistro);

    private async Task<Tarifa?> VigenteAsync(int idEspacio, CondicionTarifaria condicion) =>
        await _db.Tarifas.FirstOrDefaultAsync(t => t.IdEspacio == idEspacio && t.Condicion == condicion
                                                   && t.FechaHasta == null);

    private async Task<Espacio> BuscarEspacioAsync(int idEspacio)
    {
        return await _db.Espacios.FindAsync(idEspacio)
            ?? throw new NoEncontradoException($"No existe el espacio {idEspacio}.");
    }

    private async Task BloquearEspacioAsync(int idEspacio) =>
        await _db.Database.ExecuteSqlAsync($"SELECT id_espacio FROM espacio WHERE id_espacio = {idEspacio} FOR UPDATE");

    private static TarifaDto ADto(Tarifa t) =>
        new(t.IdTarifa, t.IdEspacio, t.Espacio.Nombre, t.Condicion, t.Monto, t.FechaDesde, t.FechaHasta,
            t.UsuarioRegistro.NombreUsuario);
}
