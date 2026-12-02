using System.Text.Json;
using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// RN31: consultas del historial de cambios. El historial lo escribe solo el DbContext
/// (Auditoria/RegistroDeCambios.cs); acá solo se lee. No hay forma de modificarlo ni de borrarlo.
/// </summary>
public class HistorialService
{
    /// <summary>Como mucho, cuántas filas devuelve una búsqueda: las más nuevas.</summary>
    public const int Maximo = 500;

    private readonly AtepDbContext _db;

    public HistorialService(AtepDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Todo lo que le pasó a una reserva, del más viejo al más nuevo: su alta, cada cambio (horario,
    /// estado, monto por un cambio de tarifa), sus espacios y sus pagos, con quién lo hizo.
    /// </summary>
    public async Task<List<HistorialDto>> DeReservaAsync(int idReserva)
    {
        if (!await _db.Reservas.AnyAsync(r => r.IdReserva == idReserva))
            throw new NoEncontradoException($"No existe la reserva {idReserva}.");

        var filas = await ConUsuario()
            .Where(h => h.IdReserva == idReserva)
            .OrderBy(h => h.FechaHora).ThenBy(h => h.IdHistorial)
            .ToListAsync();
        return filas.Select(ADto).ToList();
    }

    /// <summary>Todo lo que le pasó a un cliente y a su domicilio, del más viejo al más nuevo.</summary>
    public async Task<List<HistorialDto>> DeClienteAsync(int idCliente)
    {
        var idDomicilio = await _db.Domicilios.Where(d => d.IdCliente == idCliente).Select(d => (int?)d.IdDomicilio).FirstOrDefaultAsync()
            ?? throw new NoEncontradoException($"No existe el cliente {idCliente}.");

        var filas = await ConUsuario()
            .Where(h => (h.Tabla == "cliente" && h.IdRegistro == idCliente) || (h.Tabla == "domicilio" && h.IdRegistro == idDomicilio))
            .OrderBy(h => h.FechaHora).ThenBy(h => h.IdHistorial)
            .ToListAsync();
        return filas.Select(ADto).ToList();
    }

    /// <summary>
    /// La búsqueda general, del más nuevo al más viejo: por fechas, por usuario, por tabla y por
    /// registro. Pide el permiso HISTORIAL_CONSULTAR (HistorialController).
    /// </summary>
    public async Task<List<HistorialDto>> BuscarAsync(DateTime? desde, DateTime? hasta, int? idUsuario, bool? soloSistema,
        string? tabla, int? idRegistro, int? limite)
    {
        var consulta = ConUsuario();
        if (desde is not null)
            consulta = consulta.Where(h => h.FechaHora >= desde.Value);
        if (hasta is not null)
            consulta = consulta.Where(h => h.FechaHora < hasta.Value);
        if (idUsuario is not null)
            consulta = consulta.Where(h => h.IdUsuario == idUsuario.Value);
        if (soloSistema == true)
            consulta = consulta.Where(h => h.IdUsuario == null);
        if (!string.IsNullOrWhiteSpace(tabla))
        {
            var buscada = tabla.Trim().ToLowerInvariant();
            consulta = consulta.Where(h => h.Tabla == buscada);
        }
        if (idRegistro is not null)
            consulta = consulta.Where(h => h.IdRegistro == idRegistro.Value);

        var cuantos = Math.Clamp(limite ?? 200, 1, Maximo);
        var filas = await consulta
            .OrderByDescending(h => h.FechaHora).ThenByDescending(h => h.IdHistorial)
            .Take(cuantos)
            .ToListAsync();
        return filas.Select(ADto).ToList();
    }

    // ------------------------------------------------------------------ auxiliares

    private IQueryable<HistorialCambio> ConUsuario() =>
        _db.HistorialCambios.AsNoTracking().Include(h => h.Usuario).ThenInclude(u => u!.Empleado);

    private static HistorialDto ADto(HistorialCambio h) => new(
        h.IdHistorial,
        h.FechaHora,
        h.IdUsuario,
        h.Usuario?.NombreUsuario ?? "Sistema",
        h.Usuario is null ? null : $"{h.Usuario.Empleado.Apellido}, {h.Usuario.Empleado.Nombre}",
        h.Tabla,
        h.IdRegistro,
        h.IdReserva,
        h.Accion,
        Campos(h.Detalle),
        h.Motivo);

    /// <summary>El JSON de la columna detalle, como lista. Los valores quedan como estaban guardados.</summary>
    private static List<CambioDto> Campos(string? detalle)
    {
        if (string.IsNullOrWhiteSpace(detalle))
            return new List<CambioDto>();

        using var documento = JsonDocument.Parse(detalle);
        return documento.RootElement.EnumerateArray()
            .Select(c => new CambioDto(
                c.GetProperty("campo").GetString() ?? "",
                Valor(c, "antes"),
                Valor(c, "despues")))
            .ToList();
    }

    private static JsonElement? Valor(JsonElement campo, string nombre) =>
        campo.TryGetProperty(nombre, out var valor) && valor.ValueKind != JsonValueKind.Null ? valor.Clone() : null;
}
