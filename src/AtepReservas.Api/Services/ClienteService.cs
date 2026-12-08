using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

/// <summary>
/// Clientes del complejo. Sigue el patrón de EspacioService, con una diferencia: cada
/// cliente tiene su domicilio en otra tabla, y los dos se guardan juntos.
/// RN11 (cátedra, 01/12/2026): un cliente no se borra: se da de baja y conserva su historial. Cada
/// cliente guarda cuándo se dio de alta y qué usuario lo registró.
/// </summary>
public class ClienteService
{
    private readonly AtepDbContext _db;
    private readonly UsuarioActual _actual;

    public ClienteService(AtepDbContext db, UsuarioActual actual)
    {
        _db = db;
        _actual = actual;
    }

    /// <summary>
    /// Lista de clientes. Con dni busca el DNI exacto; con buscar, un texto en el apellido, el nombre
    /// o el DNI; con activos, solo los activos (true) o solo los dados de baja (false).
    /// </summary>
    public async Task<List<ClienteDto>> ListarAsync(string? dni, string? buscar, bool? activos = null)
    {
        // Include trae el domicilio en la misma consulta (JOIN), porque el DTO lo necesita.
        IQueryable<Cliente> consulta = ConDatos(_db.Clientes.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(dni))
        {
            var dniBuscado = dni.Trim();
            consulta = consulta.Where(c => c.Dni == dniBuscado);
        }

        if (!string.IsNullOrWhiteSpace(buscar))
        {
            // Contains se traduce a LIKE '%texto%'. La base compara sin distinguir
            // mayúsculas ni tildes, así que "gomez" encuentra a "Gómez".
            var texto = buscar.Trim();
            consulta = consulta.Where(c => c.Apellido.Contains(texto) || c.Nombre.Contains(texto) || c.Dni.StartsWith(texto));
        }

        if (activos is not null)
            consulta = consulta.Where(c => c.Activo == activos.Value);

        var clientes = await consulta.OrderBy(c => c.Apellido).ThenBy(c => c.Nombre).ToListAsync();
        return clientes.Select(ADto).ToList();
    }

    public async Task<ClienteDto> ObtenerAsync(int id)
    {
        var cliente = await BuscarAsync(id, sinSeguimiento: true);
        return ADto(cliente);
    }

    public async Task<ClienteDto> CrearAsync(ClienteGuardarDto dto)
    {
        ValidarAfiliacion(dto);                               // RN08
        await ValidarDniLibreAsync(dto.Dni, idActual: null);

        // SUPUESTO S6: cada cliente tiene un solo domicilio, y ese domicilio es solo suyo. Desde el
        // DER v9 el domicilio dice de quién es: TipoTitular = Cliente y su id en id_cliente.
        var cliente = new Cliente
        {
            Domicilio = new Domicilio { TipoTitular = TipoTitular.Cliente },
            Activo = true,
            FechaAlta = DateTime.Now,
            IdUsuarioAlta = _actual.Id,                       // el usuario responsable del alta
        };
        CopiarDatos(dto, cliente);

        _db.Clientes.Add(cliente);
        // Un solo SaveChanges guarda las dos filas en una transacción: primero el cliente (para
        // conocer su id) y después el domicilio con ese id_cliente. Si el segundo INSERT falla, el
        // primero se deshace y no queda un cliente sin domicilio.
        await _db.SaveChangesAsync();

        return await ObtenerAsync(cliente.IdCliente);
    }

    /// <summary>Cambia los datos y el domicilio. Con Activo en false lo da de baja; en true, lo da de alta.</summary>
    public async Task<ClienteDto> ModificarAsync(int id, ClienteGuardarDto dto)
    {
        var cliente = await BuscarAsync(id);
        ValidarAfiliacion(dto);                               // RN08
        await ValidarDniLibreAsync(dto.Dni, idActual: id);

        CopiarDatos(dto, cliente);   // cambia el cliente y también su domicilio
        if (!dto.Activo && cliente.Activo)
            await ValidarQueSePuedeDarDeBajaAsync(cliente);
        cliente.Activo = dto.Activo;
        await _db.SaveChangesAsync();

        return await ObtenerAsync(id);
    }

    /// <summary>
    /// RN11 (cátedra, 01/12/2026): el cliente no se borra: queda dado de baja, con sus reservas, sus
    /// pagos y su historial. Mientras esté de baja no se le pueden registrar reservas ni turnos fijos.
    /// </summary>
    public async Task DarDeBajaAsync(int id)
    {
        var cliente = await BuscarAsync(id);
        if (!cliente.Activo)
            throw new ReglaNegocioException("ESTADO", $"{cliente.Nombre} {cliente.Apellido} ya está dado de baja.");

        await ValidarQueSePuedeDarDeBajaAsync(cliente);
        cliente.Activo = false;
        await _db.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ auxiliares

    /// <summary>
    /// RN11: no se da de baja a un cliente que todavía tiene algo por delante: una reserva vigente que
    /// no pasó o un turno fijo activo. Primero hay que cancelarlos.
    /// </summary>
    private async Task ValidarQueSePuedeDarDeBajaAsync(Cliente cliente)
    {
        var ahora = DateTime.Now;
        var reservas = await _db.Reservas.CountAsync(r => r.IdCliente == cliente.IdCliente
            && r.FechaHoraFin > ahora
            && (r.Estado == EstadoReserva.Pendiente || r.Estado == EstadoReserva.Confirmada));
        var turnos = await _db.TurnosFijos.CountAsync(t => t.IdCliente == cliente.IdCliente && t.FechaBaja == null);
        if (reservas == 0 && turnos == 0)
            return;

        var pendiente = new List<string>();
        if (reservas > 0)
            pendiente.Add(reservas == 1 ? "una reserva que todavía no pasó" : $"{reservas} reservas que todavía no pasaron");
        if (turnos > 0)
            pendiente.Add(turnos == 1 ? "un turno fijo activo" : $"{turnos} turnos fijos activos");
        throw new ReglaNegocioException("RN11",
            $"No se puede dar de baja a {cliente.Nombre} {cliente.Apellido}: tiene {string.Join(" y ", pendiente)}. " +
            "Para darlo de baja, primero hay que cancelar sus reservas y dar de baja sus turnos fijos.");
    }

    private static IQueryable<Cliente> ConDatos(IQueryable<Cliente> clientes) =>
        clientes.Include(c => c.Domicilio).Include(c => c.UsuarioAlta);

    private async Task<Cliente> BuscarAsync(int id, bool sinSeguimiento = false)
    {
        // No se usa FindAsync porque hace falta traer también el domicilio.
        var consulta = sinSeguimiento ? _db.Clientes.AsNoTracking() : _db.Clientes;
        return await ConDatos(consulta).FirstOrDefaultAsync(c => c.IdCliente == id)
            ?? throw new NoEncontradoException($"No existe el cliente {id}.");
    }

    /// <summary>RN08: para cobrarle la tarifa de afiliado, el sistema tiene que tener su número de afiliado.</summary>
    private static void ValidarAfiliacion(ClienteGuardarDto dto)
    {
        if (dto.EsAfiliado && string.IsNullOrWhiteSpace(dto.NroAfiliado))
            throw new ReglaNegocioException("RN08",
                "Para registrar al cliente como afiliado hace falta su número de afiliado.",
                StatusCodes.Status400BadRequest);
    }

    private async Task ValidarDniLibreAsync(string dni, int? idActual)
    {
        var otro = await _db.Clientes.AsNoTracking()
            .Where(c => c.Dni == dni && c.IdCliente != idActual)
            .Select(c => new { c.Nombre, c.Apellido, c.Activo })
            .FirstOrDefaultAsync();
        if (otro is null)
            return;
        throw new ReglaNegocioException("DUPLICADO", otro.Activo
            ? $"Ya existe un cliente con el DNI {dni}: {otro.Apellido}, {otro.Nombre}."
            : $"Ya existe un cliente con el DNI {dni}: {otro.Apellido}, {otro.Nombre}, que está dado de baja. Volvé a darlo de alta en vez de crear otro.");
    }

    private static void CopiarDatos(ClienteGuardarDto dto, Cliente cliente)
    {
        cliente.Dni = dto.Dni;
        cliente.Nombre = Texto.Limpio(dto.Nombre);
        cliente.Apellido = Texto.Limpio(dto.Apellido);
        cliente.Telefono = dto.Telefono;
        cliente.Email = Texto.LimpioONull(dto.Email);
        cliente.EsAfiliado = dto.EsAfiliado;
        cliente.NroAfiliado = dto.EsAfiliado ? Texto.Limpio(dto.NroAfiliado!).ToUpperInvariant() : null;
        CopiarDomicilio(dto.Domicilio!, cliente.Domicilio);   // [Required] ya garantizó que viene
    }

    /// <summary>Los datos del domicilio, limpios. Lo usan también los empleados.</summary>
    public static void CopiarDomicilio(DomicilioGuardarDto origen, Domicilio domicilio)
    {
        domicilio.Calle = Texto.Limpio(origen.Calle);
        domicilio.Numero = Texto.NumeroDePuerta(origen.Numero);
        domicilio.PisoDepto = Texto.LimpioONull(origen.PisoDepto);
        domicilio.Barrio = Texto.LimpioONull(origen.Barrio);
        domicilio.Localidad = Texto.Limpio(origen.Localidad);
        domicilio.CodigoPostal = Texto.LimpioONull(origen.CodigoPostal)?.ToUpperInvariant();
    }

    public static DomicilioDto DomicilioADto(Domicilio d) =>
        new(d.Calle, d.Numero, d.PisoDepto, d.Barrio, d.Localidad, d.CodigoPostal);

    /// <summary>Necesita el domicilio y el usuario del alta cargados (ConDatos).</summary>
    private static ClienteDto ADto(Cliente c) => new(
        c.IdCliente, c.Dni, c.Nombre, c.Apellido, c.Telefono, c.Email, c.EsAfiliado, c.NroAfiliado,
        c.Activo, c.FechaAlta, c.UsuarioAlta.NombreUsuario, DomicilioADto(c.Domicilio));
}
