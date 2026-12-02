using System.Data;
using AtepReservas.Api.Auditoria;
using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace AtepReservas.Api.Services;

public class PagoService
{
    private readonly AtepDbContext _db;
    private readonly ReservaService _reservas;
    private readonly UsuarioActual _usuario;
    private readonly RegistroDeCambios _registro;

    public PagoService(AtepDbContext db, ReservaService reservas, UsuarioActual usuario, RegistroDeCambios registro)
    {
        _db = db;
        _reservas = reservas;
        _usuario = usuario;
        _registro = registro;
    }

    public async Task<List<PagoDto>> ListarAsync(int idReserva)
    {
        var existe = await _db.Reservas.AnyAsync(r => r.IdReserva == idReserva);
        if (!existe)
            throw new NoEncontradoException($"No existe la reserva {idReserva}.");

        var pagos = await _db.Pagos.AsNoTracking()
            .Include(p => p.Detalles).ThenInclude(d => d.TipoPago)
            .Include(p => p.UsuarioRegistro)
            .Where(p => p.IdReserva == idReserva)
            .OrderBy(p => p.Fecha)
            .ToListAsync();

        return pagos.Select(ADto).ToList();
    }

    /// <summary>
    /// Registra un pago (seña, a cuenta o saldo) con uno o varios medios de pago.
    /// RN05 y RN15: cuando lo pagado alcanza la seña mínima, la reserva pendiente pasa a confirmada,
    /// siempre que su horario siga libre (RN06).
    /// RN32 (01/12/2026): un pago registrado no se modifica ni se borra (no hay cómo hacerlo, y la
    /// base lo impide con triggers), y el número de ticket no se repite.
    /// Devuelve la reserva actualizada.
    /// </summary>
    public async Task<ReservaDetalleDto> RegistrarAsync(int idReserva, PagoCrearDto dto)
    {
        await _reservas.MarcarVencidasAsync();

        await using var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        // Primero se bloquean los espacios de la reserva, en el mismo orden que en el alta y la
        // modificación, y después la reserva. Con el mismo orden en todas las operaciones, dos
        // operaciones simultáneas nunca quedan esperándose entre sí (deadlock).
        await _reservas.BloquearEspaciosDeReservaAsync(idReserva);
        // Bloquea la reserva: si dos personas cargan un pago a la vez, la segunda espera
        // y calcula el saldo con el primer pago ya guardado (así nunca se cobra de más).
        await _db.Database.ExecuteSqlAsync($"SELECT id_reserva FROM reserva WHERE id_reserva = {idReserva} FOR UPDATE");

        var reserva = await _db.Reservas.FindAsync(idReserva)
            ?? throw new NoEncontradoException($"No existe la reserva {idReserva}.");

        if (reserva.Estado is EstadoReserva.Cancelada or EstadoReserva.Vencida)
            throw new ReglaNegocioException("ESTADO",
                $"La reserva está {reserva.Estado.ToString().ToLower()}: no se le pueden registrar pagos.");

        // Cada medio de pago usado tiene que existir y estar activo.
        var idsTipos = dto.Detalles.Select(d => d.IdTipoPago).Distinct().ToList();
        var activos = await _db.TiposPago
            .Where(t => idsTipos.Contains(t.IdTipoPago) && t.Activo)
            .Select(t => t.IdTipoPago)
            .ToListAsync();
        var invalidos = idsTipos.Except(activos).ToList();
        if (invalidos.Count > 0)
            throw new ReglaNegocioException("TIPO_PAGO",
                $"El medio de pago {string.Join(", ", invalidos)} no existe o no está activo.",
                StatusCodes.Status422UnprocessableEntity);

        // RN32: un ticket es un solo pago. Si ya se usó, se avisa en cuál (el UNIQUE de la base lo
        // frena igual si dos pagos con el mismo ticket llegan al mismo tiempo).
        var ticket = string.IsNullOrWhiteSpace(dto.NroTicket) ? null : dto.NroTicket.Trim();
        if (ticket is not null)
        {
            var conEseTicket = await _db.Pagos.Where(p => p.NroTicket == ticket).Select(p => (int?)p.IdReserva).FirstOrDefaultAsync();
            if (conEseTicket is not null)
                throw new ReglaNegocioException("RN32",
                    $"El ticket {ticket} ya está registrado en un pago de la reserva {conEseTicket}: un ticket no se usa dos veces.");
        }

        var totalDelPago = dto.Detalles.Sum(d => d.Monto);
        // Lo pagado hasta ahora: la suma de los detalles de todos los pagos de la reserva.
        // La suma la hace MySQL (SELECT SUM...), sin traer los pagos a memoria.
        var pagado = await _db.DetallesPago
            .Where(d => d.Pago.IdReserva == idReserva)
            .SumAsync(d => d.Monto);
        var saldo = reserva.MontoTotal - pagado;
        if (totalDelPago > saldo)
            throw new ReglaNegocioException("SALDO",
                $"El pago (${totalDelPago:N2}) supera el saldo pendiente (${saldo:N2}).",
                StatusCodes.Status422UnprocessableEntity);

        // Un PAGO con un DETALLE_PAGO por cada medio. EF guarda los dos niveles juntos.
        var pago = new Pago
        {
            IdReserva = idReserva,
            IdUsuarioRegistro = _usuario.Id,   // RN25: quién cobró
            NroTicket = ticket,
            Concepto = Texto.Limpio(dto.Concepto),
            Fecha = DateTime.Now,
        };
        foreach (var detalle in dto.Detalles)
            pago.Detalles.Add(new DetallePago { IdTipoPago = detalle.IdTipoPago, Monto = detalle.Monto });
        _db.Pagos.Add(pago);

        // RN05 + RN15: con la seña mínima completa, la reserva queda confirmada y deja de vencer.
        // Cuánto deja de seña lo decide el cliente: puede pagar más que el mínimo.
        // SUPUESTO C3: la seña se puede completar en varios pagos. Se compara todo lo pagado
        // hasta ahora, no solo este pago.
        // (Una reserva solo de canchas nace confirmada, porque no lleva seña: RN20.)
        // RN15 (29/11/2026): la seña mínima es la de sus espacios (CalculoDeSenia).
        if (reserva.Estado == EstadoReserva.Pendiente
            && pagado + totalDelPago >= await SeniaMinimaAsync(reserva))
        {
            // RN06: una pendiente no guarda la fecha. Si otra reserva se confirmó en ese horario,
            // la seña llega tarde: se responde 409 y el pago no se registra.
            await _reservas.VerificarQueSigueLibreAsync(reserva);
            reserva.Estado = EstadoReserva.Confirmada;
        }

        // RN31: el pago, sus medios y, si la confirma, el cambio de estado de la reserva quedan en el
        // historial de la reserva, a nombre de quien cobró.
        using (_registro.ConMotivo($"Pago registrado: {pago.Concepto}"))
            await _db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return await _reservas.ObtenerAsync(idReserva);
    }

    /// <summary>
    /// RN15: lo mínimo que hay que pagar para confirmar la reserva, según sus espacios. RN20 y RN24:
    /// una reserva solo de canchas, o un evento oficial, no lleva seña (ya nace confirmada).
    /// </summary>
    private async Task<decimal> SeniaMinimaAsync(Reserva reserva)
    {
        var espacios = await _db.ReservasEspacios
            .Where(re => re.IdReserva == reserva.IdReserva)
            .Select(re => re.Espacio)
            .ToListAsync();
        return CalculoDeSenia.Minima(espacios, reserva.MontoTotal);
    }

    /// <summary>Pasa un pago (con sus detalles, sus medios y su usuario ya cargados) a DTO.</summary>
    public static PagoDto ADto(Pago p) => new(
        p.IdPago,
        p.Fecha,
        p.NroTicket,
        p.Concepto,
        p.Total,
        p.UsuarioRegistro.NombreUsuario,
        p.Detalles.Select(d => new DetallePagoDto(d.TipoPago.Nombre, d.Monto)).ToList());
}
