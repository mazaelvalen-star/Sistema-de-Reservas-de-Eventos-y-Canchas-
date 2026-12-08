using System.Data;
using AtepReservas.Api.Auditoria;
using AtepReservas.Api.Data;
using AtepReservas.Api.DTOs;
using AtepReservas.Api.Errors;
using AtepReservas.Api.Models;
using AtepReservas.Api.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AtepReservas.Api.Services;

/// <summary>
/// El corazón del sistema. Cada método público es un caso de uso y cada regla de negocio
/// que aplica figura con su código del relevamiento (RN01, RN03...).
/// </summary>
public class ReservaService
{
    private readonly AtepDbContext _db;
    private readonly ReglasOptions _reglas;
    private readonly EspacioService _espacios;
    private readonly TurnoFijoService _turnos;
    private readonly UsuarioActual _usuario;
    private readonly RegistroDeCambios _registro;

    public ReservaService(AtepDbContext db, IOptions<ReglasOptions> reglas, EspacioService espacios,
        TurnoFijoService turnos, UsuarioActual usuario, RegistroDeCambios registro)
    {
        _db = db;
        _reglas = reglas.Value;
        _espacios = espacios;
        _turnos = turnos;
        _usuario = usuario;
        _registro = registro;
    }

    // ================================================================== consultas

    /// <summary>
    /// Calendario: reservas que se pisan con la ventana [desde, hasta), con filtros opcionales.
    /// idTurnoFijo trae las semanas de un turno fijo (RN22).
    /// </summary>
    public async Task<List<ReservaResumenDto>> ListarAsync(DateTime? desde, DateTime? hasta,
        int? idEspacio, int? idCliente, EstadoReserva? estado, int? idTurnoFijo = null)
    {
        await MarcarVencidasAsync();
        await _turnos.ExtenderAsync();

        IQueryable<Reserva> consulta = _db.Reservas.AsNoTracking();
        if (desde is not null)
            consulta = consulta.Where(r => r.FechaHoraFin > desde.Value);
        if (hasta is not null)
            consulta = consulta.Where(r => r.FechaHoraInicio < hasta.Value);
        if (idEspacio is not null)
            consulta = consulta.Where(r => r.Espacios.Any(re => re.IdEspacio == idEspacio.Value));
        if (idCliente is not null)
            consulta = consulta.Where(r => r.IdCliente == idCliente.Value);
        if (estado is not null)
            consulta = consulta.Where(r => r.Estado == estado.Value);
        if (idTurnoFijo is not null)
            consulta = consulta.Where(r => r.IdTurnoFijo == idTurnoFijo.Value);

        // Include = traer también los datos relacionados (JOIN), para poder armar el DTO.
        var reservas = await consulta
            .Include(r => r.Cliente)
            .Include(r => r.Espacios).ThenInclude(re => re.Espacio)
            .OrderBy(r => r.FechaHoraInicio)
            .ToListAsync();

        return reservas.Select(r => new ReservaResumenDto(
                r.IdReserva,
                Titular(r),
                r.FechaHoraInicio,
                r.FechaHoraFin,
                r.Estado,
                r.MontoTotal,
                r.Espacios.Select(re => re.Espacio.Nombre).ToList(),
                r.IdTurnoFijo,
                r.EventoOficial))
            .ToList();
    }

    /// <summary>
    /// A nombre de quién figura la reserva. RN24: un evento oficial del gremio no tiene cliente,
    /// así que se muestra con el nombre de la actividad.
    /// </summary>
    private static string Titular(Reserva r) =>
        r.Cliente is null ? $"Evento oficial: {r.TipoEvento}" : $"{r.Cliente.Apellido}, {r.Cliente.Nombre}";

    public async Task<ReservaDetalleDto> ObtenerAsync(int id)
    {
        await MarcarVencidasAsync();

        var reserva = await _db.Reservas.AsNoTracking()
            .Include(r => r.Cliente)
            .Include(r => r.UsuarioRegistro)
            .Include(r => r.Espacios).ThenInclude(re => re.Espacio)
            .FirstOrDefaultAsync(r => r.IdReserva == id)
            ?? throw new NoEncontradoException($"No existe la reserva {id}.");

        // Los pagos van en una consulta aparte: con dos listas en el mismo JOIN, cada espacio
        // se repetiría una vez por cada pago.
        reserva.Pagos = await _db.Pagos.AsNoTracking()
            .Include(p => p.Detalles).ThenInclude(d => d.TipoPago)
            .Include(p => p.UsuarioRegistro)
            .Where(p => p.IdReserva == id)
            .ToListAsync();

        return ADetalle(reserva);
    }

    // ================================================================== alta

    public async Task<ReservaDetalleDto> CrearAsync(ReservaCrearDto dto)
    {
        var inicio = dto.FechaHoraInicio!.Value;   // [Required] ya garantizó que vienen
        var fin = dto.FechaHoraFin!.Value;
        var ahora = DateTime.Now;
        ValidarHorario(inicio, fin, dto.IngresoDecoracion, ahora);
        var idsEspacios = ValidarListaDeEspacios(dto.IdsEspacios);

        // RN24 (29/11/2026): una actividad del gremio se anota como evento oficial, no a nombre de
        // una persona. No tiene cliente y lleva el nombre de la actividad en TipoEvento.
        Cliente? cliente = null;
        var condicion = CondicionTarifaria.NoAfiliado;
        if (dto.EventoOficial)
        {
            if (dto.IdCliente is not null)
                throw new ReglaNegocioException("RN24",
                    "Un evento oficial del gremio no va a nombre de un cliente: sacá el cliente o desmarcá «evento oficial».",
                    StatusCodes.Status422UnprocessableEntity);
            if (string.IsNullOrWhiteSpace(dto.TipoEvento))
                throw new ReglaNegocioException("RN24",
                    "Escribí el nombre de la actividad del gremio, por ejemplo «Asamblea de delegados».",
                    StatusCodes.Status400BadRequest);
        }
        else
        {
            if (dto.IdCliente is null)
                throw new ReglaNegocioException("CLIENTE", "Indicá el cliente.", StatusCodes.Status400BadRequest);
            cliente = await _db.Clientes.FindAsync(dto.IdCliente.Value)
                ?? throw new NoEncontradoException($"No existe el cliente {dto.IdCliente}.");
            // RN08: el cliente paga la tarifa de afiliado solo si se registró como afiliado.
            condicion = cliente.EsAfiliado ? CondicionTarifaria.Afiliado : CondicionTarifaria.NoAfiliado;
        }

        await MarcarVencidasAsync();
        await _turnos.ExtenderAsync();   // los turnos fijos tienen que tener creadas sus semanas (RN22)

        // Transacción: o se guarda la reserva completa con sus renglones, o no se guarda nada.
        // Si algo de acá abajo lanza una excepción, al salir del método la transacción
        // se deshace sola (rollback) y se liberan los bloqueos.
        await using var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await BloquearEspaciosAsync(idsEspacios);

        var espacios = await _db.Espacios.Where(e => idsEspacios.Contains(e.IdEspacio)).ToListAsync();
        ValidarEspacios(idsEspacios, espacios);
        ValidarCapacidad(dto.CantidadInvitados, espacios);                                       // RN03
        CalculoDeReserva.ValidarHorasEnteras(espacios, inicio, fin);                              // RN23
        // RN01 y RN17: el horario que ocupa empieza en el ingreso para decorar, si lo hay.
        await VerificarSuperposicionAsync(espacios, dto.IngresoDecoracion ?? inicio, fin, excluirReserva: null);

        // RN24: un evento oficial del gremio no se cobra, así que no necesita tarifa.
        decimal monto = 0;
        if (!dto.EventoOficial)
        {
            // RN07: cada espacio se cobra con su tarifa para la condición del cliente; las canchas, por hora.
            var tarifas = await TarifasAsync(idsEspacios, condicion);
            var sinTarifa = espacios.Where(e => tarifas.All(t => t.IdEspacio != e.IdEspacio)).Select(e => e.Nombre).ToList();
            if (sinTarifa.Count > 0)
            {
                var paraQuien = condicion == CondicionTarifaria.Afiliado ? "afiliados" : "no afiliados";
                throw new ReglaNegocioException("RN07",
                    $"No hay tarifa para {paraQuien} en: {string.Join(", ", sinTarifa)}. Hay que cargarla antes de reservar.",
                    StatusCodes.Status422UnprocessableEntity);
            }
            monto = CalculoDeReserva.Monto(espacios, tarifas, inicio, fin);
        }

        var reserva = new Reserva
        {
            IdCliente = cliente?.IdCliente,             // null en un evento oficial (RN24)
            IdUsuarioRegistro = _usuario.Id,            // RN25: quién la registró
            FechaHoraInicio = inicio,
            FechaHoraFin = fin,
            // RN21: este monto sigue la tarifa vigente hasta que la reserva se paga del todo
            // (lo actualiza ActualizarMontosAsync cuando cambia una tarifa).
            MontoTotal = monto,
            EventoOficial = dto.EventoOficial,
            // RN05: una reserva que lleva seña nace pendiente y la confirma el pago de la seña.
            // RN20: las canchas no llevan seña: una reserva solo de canchas queda confirmada al registrarla.
            // RN24: un evento oficial tampoco lleva seña.
            Estado = !dto.EventoOficial && CalculoDeReserva.LlevaSenia(espacios) ? EstadoReserva.Pendiente : EstadoReserva.Confirmada,
            FechaRegistro = ahora,                      // desde acá se cuenta el plazo de la seña (C12)
        };
        CopiarDatosDelEvento(dto, reserva);
        foreach (var espacio in espacios)
            reserva.Espacios.Add(new ReservaEspacio { IdEspacio = espacio.IdEspacio });

        _db.Reservas.Add(reserva);
        await _db.SaveChangesAsync();      // INSERT de la reserva y de sus renglones
        await transaccion.CommitAsync();   // confirma y libera el bloqueo de los espacios

        return await ObtenerAsync(reserva.IdReserva);
    }

    // ================================================================== modificación

    /// <summary>
    /// Cambia horario y datos del evento. Los espacios se mantienen.
    /// SUPUESTO C6: para cambiar los espacios de una reserva, se cancela y se registra otra.
    /// </summary>
    public async Task<ReservaDetalleDto> ModificarAsync(int id, ReservaModificarDto dto)
    {
        var inicio = dto.FechaHoraInicio!.Value;
        var fin = dto.FechaHoraFin!.Value;
        var ahora = DateTime.Now;
        ValidarHorario(inicio, fin, dto.IngresoDecoracion, ahora);

        await MarcarVencidasAsync();
        await _turnos.ExtenderAsync();

        await using var transaccion = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        var reserva = await _db.Reservas
            .Include(r => r.Espacios).ThenInclude(re => re.Espacio)
            .FirstOrDefaultAsync(r => r.IdReserva == id)
            ?? throw new NoEncontradoException($"No existe la reserva {id}.");
        ValidarQueSigaVigente(reserva, "modificar");
        // RN35 (01/12/2026): una reserva que ya empezó no se modifica. Si se pudiera, una reserva ya
        // usada y pagada se podría pasar a otra fecha y usar dos veces.
        if (reserva.FechaHoraInicio <= ahora)
            throw new ReglaNegocioException("RN35",
                $"La reserva {reserva.IdReserva} ya empezó: no se puede modificar ni pasar a otra fecha.");
        // RN24: un evento oficial se muestra con el nombre de la actividad: no puede quedar sin él.
        if (reserva.EventoOficial && string.IsNullOrWhiteSpace(dto.TipoEvento))
            throw new ReglaNegocioException("RN24",
                "Un evento oficial del gremio lleva el nombre de la actividad: no lo dejes vacío.",
                StatusCodes.Status400BadRequest);

        var espacios = reserva.Espacios.Select(re => re.Espacio).ToList();
        var idsEspacios = espacios.Select(e => e.IdEspacio).OrderBy(x => x).ToList();
        await BloquearEspaciosAsync(idsEspacios);
        ValidarCapacidad(dto.CantidadInvitados, espacios);                                       // RN03
        CalculoDeReserva.ValidarHorasEnteras(espacios, inicio, fin);                              // RN23
        await VerificarSuperposicionAsync(espacios, dto.IngresoDecoracion ?? inicio, fin, excluirReserva: id); // RN01, RN17

        var horasAntes = (reserva.FechaHoraFin - reserva.FechaHoraInicio).TotalHours;
        reserva.FechaHoraInicio = inicio;
        reserva.FechaHoraFin = fin;
        CopiarDatosDelEvento(dto, reserva);

        // RN07 y RN21: si todavía no está pagada del todo, el monto se vuelve a calcular con las
        // tarifas vigentes y el horario nuevo (en las canchas cambia con las horas).
        // SUPUESTO C10: nunca queda por debajo de lo que ya se pagó. Si falta alguna tarifa, el
        // monto queda como estaba. Un evento oficial sigue sin cargo (RN24).
        // RN09 (29/11/2026): pasar la reserva a otra fecha es lo que se ofrece en vez de devolver lo
        // pagado. Los pagos quedan en la reserva; si estaba pagada del todo, el precio no cambia.
        var pagado = await PagadoAsync(id);
        if (!reserva.EventoOficial)
        {
            var cliente = await _db.Clientes.FindAsync(reserva.IdCliente);
            var condicion = cliente!.EsAfiliado ? CondicionTarifaria.Afiliado : CondicionTarifaria.NoAfiliado;
            var tarifas = await TarifasAsync(idsEspacios, condicion);
            if (pagado < reserva.MontoTotal)
            {
                if (espacios.All(e => tarifas.Any(t => t.IdEspacio == e.IdEspacio)))
                    reserva.MontoTotal = Math.Max(CalculoDeReserva.Monto(espacios, tarifas, inicio, fin), pagado);
            }
            else
            {
                // RN34 (01/12/2026): ya pagada del todo, el precio quedó fijo para lo que se pagó.
                // Pero si ahora usa más horas de cancha, las horas de más se cobran con la tarifa
                // vigente: si no, se pagaría una hora y se jugarían tres. Aparece un saldo.
                var horasDeMas = (decimal)((fin - inicio).TotalHours - horasAntes);
                var canchas = espacios.Where(e => e.Tipo == TipoEspacio.Cancha).ToList();
                if (horasDeMas > 0 && canchas.Count > 0)
                {
                    var sinTarifa = canchas.Where(c => tarifas.All(t => t.IdEspacio != c.IdEspacio)).Select(c => c.Nombre).ToList();
                    if (sinTarifa.Count > 0)
                        throw new ReglaNegocioException("RN07",
                            $"No hay tarifa para cobrar las horas de más en: {string.Join(", ", sinTarifa)}.",
                            StatusCodes.Status422UnprocessableEntity);
                    reserva.MontoTotal += canchas.Sum(c => tarifas.First(t => t.IdEspacio == c.IdEspacio).Monto) * horasDeMas;
                }
            }
        }

        await _db.SaveChangesAsync();
        await transaccion.CommitAsync();

        return await ObtenerAsync(id);
    }

    // ================================================================== cancelación

    /// <summary>
    /// SUPUESTO RN10: la reserva no se borra; pasa a Cancelada y su horario queda libre.
    /// RN09: quien cancela pierde lo que pagó, la seña y también el saldo (confirmado el 29/11/2026):
    /// el complejo no hace devoluciones. Por eso no se calcula ninguna y los pagos quedan como
    /// están. Lo único que se ofrece es pasar la reserva a otra fecha (ModificarAsync).
    /// Una semana de un turno fijo se cancela igual: si avisan que no van, no pagan nada (RN22).
    /// </summary>
    public async Task<ReservaDetalleDto> CancelarAsync(int id, string? motivo = null)
    {
        await MarcarVencidasAsync();

        var reserva = await _db.Reservas.FindAsync(id)
            ?? throw new NoEncontradoException($"No existe la reserva {id}.");
        ValidarQueSigaVigente(reserva, "cancelar");

        reserva.Estado = EstadoReserva.Cancelada;
        // RN31: quién la canceló y cuándo quedan en el historial; el motivo, si lo escribieron.
        using (_registro.ConMotivo(motivo))
            await _db.SaveChangesAsync();

        return await ObtenerAsync(id);
    }

    /// <summary>
    /// SUPUESTO C12: las pendientes que pasaron su plazo sin seña (contado desde fecha_registro)
    /// pasan a Vencida. No liberan nada, porque una pendiente no ocupa la fecha (RN06): sirve para
    /// que no queden pendientes viejas en el calendario. Se ejecuta antes de cada operación, así no
    /// hace falta un proceso aparte.
    /// </summary>
    public async Task MarcarVencidasAsync()
    {
        var limite = _reglas.LimitePendientes(DateTime.Now);
        if (limite is null)
            return;   // vencimiento desactivado

        // Primero se consulta si hay alguna vencida. Un SELECT común no bloquea filas, y casi
        // siempre devuelve una lista vacía: en ese caso no se ejecuta ningún UPDATE.
        // No conviene mandar directamente un UPDATE que recorra todas las pendientes: bloquea
        // filas que un pago simultáneo puede estar usando, y MySQL corta a uno de los dos (deadlock).
        var limiteValor = limite.Value;
        var idsVencidas = await _db.Reservas
            .Where(r => r.Estado == EstadoReserva.Pendiente && r.FechaRegistro <= limiteValor)
            .Select(r => r.IdReserva)
            .ToListAsync();
        if (idsVencidas.Count == 0)
            return;

        // Se actualizan de a una, y solo si sigue pendiente: si justo se registró la seña de alguna,
        // ya está confirmada y no se toca. RN31: cada una que vence queda en el historial como un
        // cambio del sistema. ExecuteUpdate no pasa por SaveChanges, así que la fila se arma acá, y
        // las dos cosas van en la misma transacción.
        await using var transaccion = _db.Database.CurrentTransaction is null
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted)
            : null;
        using (_registro.ComoSistema($"Venció sin seña: pasaron {_reglas.HorasVencimientoPendiente} horas desde que se registró (C12)"))
        {
            foreach (var id in idsVencidas)
            {
                var cambiadas = await _db.Reservas
                    .Where(r => r.IdReserva == id && r.Estado == EstadoReserva.Pendiente)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.Estado, EstadoReserva.Vencida));
                if (cambiadas == 1)
                    _db.HistorialCambios.Add(_registro.Fila("reserva", id, id, AccionHistorial.Modificacion,
                        new CampoCambiado("estado", nameof(EstadoReserva.Pendiente), nameof(EstadoReserva.Vencida))));
            }
            await _db.SaveChangesAsync();
        }
        if (transaccion is not null)
            await transaccion.CommitAsync();
    }

    // ================================================================== reglas

    private static void ValidarHorario(DateTime inicio, DateTime fin, DateTime? ingresoDecoracion, DateTime ahora)
    {
        if (fin <= inicio)
            throw new ReglaNegocioException("HORARIO", "El fin tiene que ser posterior al inicio.",
                StatusCodes.Status400BadRequest);
        // C5 (confirmado): no se cargan reservas con fecha pasada. Del cuaderno del complejo se pasan
        // solo las reservas que vienen.
        if (inicio <= ahora)
            throw new ReglaNegocioException("HORARIO", "No se puede reservar en una fecha que ya pasó.",
                StatusCodes.Status400BadRequest);
        // RN17: el ingreso para decorar ocupa el espacio desde esa hora (ver ConsultasReserva).
        // C1 (confirmado): vale cualquier día, siempre que sea antes del inicio. Los eventos suelen
        // ser viernes, sábados y domingos.
        if (ingresoDecoracion is not null && ingresoDecoracion > inicio)
            throw new ReglaNegocioException("RN17", "El ingreso para decorar tiene que ser antes del inicio del evento.",
                StatusCodes.Status400BadRequest);
    }

    private static List<int> ValidarListaDeEspacios(List<int> ids)
    {
        if (ids.Distinct().Count() != ids.Count)
            throw new ReglaNegocioException("ESPACIO_REPETIDO", "Un espacio no puede repetirse en la misma reserva.",
                StatusCodes.Status400BadRequest);

        // Ordenados de menor a mayor: así todas las reservas bloquean los espacios en el mismo
        // orden y dos operaciones simultáneas nunca quedan esperándose entre sí (deadlock).
        return ids.OrderBy(id => id).ToList();
    }

    private static void ValidarEspacios(List<int> pedidos, List<Espacio> encontrados)
    {
        var inexistentes = pedidos.Except(encontrados.Select(e => e.IdEspacio)).ToList();
        if (inexistentes.Count > 0)
            throw new NoEncontradoException($"No existe el espacio {string.Join(", ", inexistentes)}.");

        var deshabilitados = encontrados.Where(e => !e.Habilitado).Select(e => e.Nombre).ToList();
        if (deshabilitados.Count > 0)
            throw new ReglaNegocioException("ESPACIO_DESHABILITADO",
                $"No se puede reservar: {string.Join(", ", deshabilitados)} está deshabilitado.",
                StatusCodes.Status422UnprocessableEntity);
    }

    /// <summary>SUPUESTO RN03: los invitados no pueden superar la capacidad sumada de los espacios elegidos.</summary>
    private static void ValidarCapacidad(int? invitados, List<Espacio> espacios)
    {
        if (invitados is null)
            return;   // RN16: se puede informar más tarde, al dejar la seña

        var capacidad = espacios.Sum(e => e.Capacidad);
        if (invitados > capacidad)
            throw new ReglaNegocioException("RN03",
                $"{invitados} invitados superan la capacidad de los espacios elegidos ({capacidad}).",
                StatusCodes.Status422UnprocessableEntity);
    }

    /// <summary>
    /// Bloquea las filas de esos espacios hasta el Commit (SELECT ... FOR UPDATE).
    /// Si otra persona está reservando alguno de los mismos espacios en ese momento, esta línea
    /// espera a que termine, y recién después se controla la superposición. Sin el bloqueo,
    /// dos reservas simultáneas podrían ver el horario libre y guardarse las dos.
    /// </summary>
    private async Task BloquearEspaciosAsync(List<int> idsOrdenados)
    {
        foreach (var id in idsOrdenados)
            await _db.Database.ExecuteSqlAsync($"SELECT id_espacio FROM espacio WHERE id_espacio = {id} FOR UPDATE");
    }

    /// <summary>
    /// RN01: no se acepta si algún espacio ya tiene una reserva confirmada que se pisa con
    /// [desde, fin). «desde» es el ingreso para decorar, o el inicio si no hay (RN17).
    /// </summary>
    private async Task VerificarSuperposicionAsync(List<Espacio> espacios, DateTime desde, DateTime fin,
        int? excluirReserva)
    {
        var ids = espacios.Select(e => e.IdEspacio).ToList();
        var conflictos = await _db.ReservasEspacios
            .Where(re => ids.Contains(re.IdEspacio))
            .QueOcupan(desde, fin, excluirReserva)
            .Select(re => new ConflictoDto(re.IdReserva, re.IdEspacio, re.Espacio.Nombre,
                re.Reserva.FechaHoraInicio, re.Reserva.FechaHoraFin, re.Reserva.Estado))
            .ToListAsync();

        if (conflictos.Count == 0)
            return;

        // Para no dejar al cliente sin respuesta: espacios del mismo tipo que sí están libres.
        var tiposOcupados = espacios
            .Where(e => conflictos.Any(c => c.IdEspacio == e.IdEspacio))
            .Select(e => e.Tipo)
            .Distinct();
        var alternativas = new List<EspacioDto>();
        foreach (var tipo in tiposOcupados)
        {
            var libres = await _espacios.ListarDisponiblesAsync(desde, fin, tipo);
            alternativas.AddRange(libres.Where(l => !ids.Contains(l.IdEspacio)));
        }

        throw new ReglaNegocioException("RN01",
            "El horario se superpone con otra reserva confirmada de alguno de los espacios.",
            StatusCodes.Status409Conflict,
            new { conflictos, alternativas });
    }

    // ================================================================== para pagos y tarifas

    /// <summary>
    /// Bloquea los espacios de una reserva (SELECT ... FOR UPDATE), ordenados de menor a mayor
    /// como en el alta. Lo usa PagoService antes de bloquear la reserva.
    /// </summary>
    public async Task BloquearEspaciosDeReservaAsync(int idReserva)
    {
        var ids = await _db.ReservasEspacios
            .Where(re => re.IdReserva == idReserva)
            .Select(re => re.IdEspacio)
            .OrderBy(id => id)
            .ToListAsync();
        await BloquearEspaciosAsync(ids);
    }

    /// <summary>
    /// RN06 y RN01: antes de confirmar una reserva con la seña, controla que sus espacios sigan
    /// libres. Una pendiente no guarda la fecha, así que otra reserva pudo confirmarse en ese
    /// horario mientras tanto. Hay que llamarlo con los espacios ya bloqueados.
    /// </summary>
    public async Task VerificarQueSigueLibreAsync(Reserva reserva)
    {
        var espacios = await _db.ReservasEspacios
            .Where(re => re.IdReserva == reserva.IdReserva)
            .Select(re => re.Espacio)
            .ToListAsync();
        await VerificarSuperposicionAsync(espacios, reserva.IngresoDecoracion ?? reserva.FechaHoraInicio,
            reserva.FechaHoraFin, excluirReserva: reserva.IdReserva);
    }

    /// <summary>
    /// RN21: el precio de una reserva sigue la tarifa vigente hasta que se paga del todo. Cuando
    /// cambia una tarifa, se recalcula el monto de las reservas pendientes o confirmadas que
    /// incluyen ese espacio, son de un cliente de esa condición y no están pagadas del todo.
    /// SUPUESTO C10: no se tocan las reservas que ya empezaron, y el monto nuevo nunca queda por
    /// debajo de lo que ya se pagó.
    /// </summary>
    public async Task ActualizarMontosAsync(int idEspacio, CondicionTarifaria condicion)
    {
        var ahora = DateTime.Now;
        var esAfiliado = condicion == CondicionTarifaria.Afiliado;
        var reservas = await _db.Reservas
            .Include(r => r.Espacios).ThenInclude(re => re.Espacio)
            .Where(r => (r.Estado == EstadoReserva.Pendiente || r.Estado == EstadoReserva.Confirmada)
                        && !r.EventoOficial                               // RN24: siguen sin cargo
                        && r.FechaHoraInicio > ahora
                        && r.Cliente!.EsAfiliado == esAfiliado
                        && r.Espacios.Any(re => re.IdEspacio == idEspacio))
            .ToListAsync();
        if (reservas.Count == 0)
            return;

        // Lo pagado de cada una, en una sola consulta.
        var ids = reservas.Select(r => r.IdReserva).ToList();
        var detalles = await _db.DetallesPago
            .Where(d => ids.Contains(d.Pago.IdReserva))
            .Select(d => new { d.Pago.IdReserva, d.Monto })
            .ToListAsync();
        var pagados = detalles.GroupBy(d => d.IdReserva).ToDictionary(g => g.Key, g => g.Sum(d => d.Monto));

        var idsEspacios = reservas.SelectMany(r => r.Espacios.Select(re => re.IdEspacio)).Distinct().ToList();
        var tarifas = await TarifasAsync(idsEspacios, condicion);

        foreach (var reserva in reservas)
        {
            var pagado = pagados.GetValueOrDefault(reserva.IdReserva);
            if (pagado >= reserva.MontoTotal)
                continue;   // pagada del todo: el precio quedó fijo
            var espacios = reserva.Espacios.Select(re => re.Espacio).ToList();
            if (espacios.Any(e => tarifas.All(t => t.IdEspacio != e.IdEspacio)))
                continue;   // falta la tarifa de algún espacio: queda como estaba
            reserva.MontoTotal = Math.Max(
                CalculoDeReserva.Monto(espacios, tarifas, reserva.FechaHoraInicio, reserva.FechaHoraFin), pagado);
        }

        await _db.SaveChangesAsync();
    }

    /// <summary>Las tarifas vigentes de esos espacios para la condición (RN27: las del historial no cuentan).</summary>
    private async Task<List<Tarifa>> TarifasAsync(List<int> idsEspacios, CondicionTarifaria condicion) =>
        await _db.Tarifas
            .Where(t => idsEspacios.Contains(t.IdEspacio) && t.Condicion == condicion && t.FechaHasta == null)
            .ToListAsync();

    /// <summary>Lo pagado de una reserva: la suma de los detalles de todos sus pagos (la hace MySQL).</summary>
    private async Task<decimal> PagadoAsync(int idReserva) =>
        await _db.DetallesPago
            .Where(d => d.Pago.IdReserva == idReserva)
            .SumAsync(d => d.Monto);

    private static void ValidarQueSigaVigente(Reserva reserva, string accion)
    {
        if (reserva.Estado is EstadoReserva.Cancelada or EstadoReserva.Vencida)
            throw new ReglaNegocioException("ESTADO",
                $"No se puede {accion} la reserva {reserva.IdReserva}: está {reserva.Estado.ToString().ToLower()}.");
    }

    private static void CopiarDatosDelEvento(ReservaModificarDto dto, Reserva reserva)
    {
        // RN17 (cátedra, 01/12/2026): la decoración es un sí/no; si es sí, desde cuándo. Si no lo
        // mandan, se deduce de si mandaron la hora de ingreso.
        var decoran = dto.LlevaDecoracion ?? dto.IngresoDecoracion is not null;
        if (decoran && dto.IngresoDecoracion is null)
            throw new ReglaNegocioException("RN17", "Indicá el día y la hora en que ingresan a decorar.",
                StatusCodes.Status400BadRequest);
        if (!decoran && dto.IngresoDecoracion is not null)
            throw new ReglaNegocioException("RN17",
                "Hay una hora de ingreso para decorar, pero dice que no decoran: marcá que ingresan a decorar o sacá la hora.",
                StatusCodes.Status400BadRequest);
        // RN16 y RN28: el armado se elige de dos listas, que van juntas: cuántas mesas y cuántas
        // sillas lleva cada una (hasta 12).
        if ((dto.CantidadMesas is null) != (dto.SillasPorMesa is null))
            throw new ReglaNegocioException("RN28", "Indicá las dos cosas del armado: cuántas mesas y cuántas sillas por mesa.",
                StatusCodes.Status400BadRequest);

        reserva.LlevaDecoracion = decoran;
        reserva.IngresoDecoracion = dto.IngresoDecoracion;
        reserva.TipoEvento = Texto.LimpioONull(dto.TipoEvento);
        reserva.CantidadInvitados = dto.CantidadInvitados;
        reserva.CantidadMesas = dto.CantidadMesas;
        reserva.SillasPorMesa = dto.SillasPorMesa;
        reserva.DetalleArmado = string.IsNullOrWhiteSpace(dto.DetalleArmado) ? null : dto.DetalleArmado.Trim();
    }

    private ReservaDetalleDto ADetalle(Reserva r)
    {
        var pagado = r.Pagos.Sum(p => p.Total);
        return new ReservaDetalleDto(
            r.IdReserva,
            r.IdCliente,
            Titular(r),
            r.FechaHoraInicio,
            r.FechaHoraFin,
            r.LlevaDecoracion,
            r.IngresoDecoracion,
            r.TipoEvento,
            r.CantidadInvitados,
            r.CantidadMesas,
            r.SillasPorMesa,
            r.DetalleArmado,
            r.IdTurnoFijo,
            r.Estado,
            r.FechaRegistro,
            r.UsuarioRegistro.NombreUsuario,
            r.Estado == EstadoReserva.Pendiente ? _reglas.VencimientoDe(r.FechaRegistro) : null,
            r.EventoOficial,
            r.MontoTotal,
            // RN15: lo mínimo para confirmarla, según sus espacios. RN20 y RN24: una reserva solo de
            // canchas, o un evento oficial, no lleva seña.
            !r.EventoOficial && CalculoDeReserva.LlevaSenia(r.Espacios.Select(re => re.Espacio))
                ? CalculoDeSenia.Minima(r.Espacios.Select(re => re.Espacio), r.MontoTotal) : 0,
            pagado,
            r.MontoTotal - pagado,
            r.Espacios.Select(re => new ReservaEspacioDto(re.IdEspacio, re.Espacio.Nombre, re.Espacio.Tipo)).ToList(),
            r.Pagos.OrderBy(p => p.Fecha).Select(PagoService.ADto).ToList());
    }
}
