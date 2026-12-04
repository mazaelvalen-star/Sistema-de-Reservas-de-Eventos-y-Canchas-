// Detalle de una reserva: sus datos, la cuenta (total, seña, pagado y saldo), los pagos y el
// historial de cambios. Desde acá se cobra (RF17), se modifica el horario o los datos del evento
// (RF10) y se cancela (RF11, RN09: quien cancela pierde la seña).
// Correcciones de la cátedra (01/12/2026): el historial muestra cada cambio con quién lo hizo
// (RN31); el armado se elige de listas (RN28) y la decoración es un sí/no; antes de cobrar o de
// cancelar se pide confirmación.

import { borrar, consulta, get, post, put } from '../api.js';
import {
  camposArmado,
  camposDecoracion,
  camposHorario,
  claseTipo,
  engancharArmadoYDecoracion,
  leerArmadoYDecoracion,
  leerHorario,
} from '../componentes.js';
import { fechaHora, hora, isoDia, leerFecha, plata, rango } from '../formato.js';
import { html } from '../html.js';
import { lineaDeTiempo, nombresPorId } from '../historial-vista.js';
import { cabecera } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import {
  abrirVentana,
  avisar,
  cargando,
  confirmar,
  confirmarConMotivo,
  estado,
  leerFormulario,
  limpiarError,
  mientrasEspera,
  mostrarError,
  mostrarErrorEnFormulario,
  opciones,
  vacio,
} from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

/** «15 mesas de 10 sillas (150 lugares)» */
const textoArmado = (r) =>
  r.cantidadMesas
    ? `${r.cantidadMesas} ${r.cantidadMesas === 1 ? 'mesa' : 'mesas'} de ${r.sillasPorMesa} ${r.sillasPorMesa === 1 ? 'silla' : 'sillas'} (${r.cantidadMesas * r.sillasPorMesa} lugares)`
    : 'Sin indicar';

export default async function reservaDetalle(lugar, { parametros }) {
  lugar.innerHTML = String(cargando());
  const id = parametros[0];
  let reserva = await get(`/reservas/${id}`);
  const [tiposPagoTodos, espaciosTodos] = await Promise.all([get('/tipos-pago'), get('/espacios')]);
  const tiposPago = tiposPagoTodos.filter((t) => t.activo);
  // El historial guarda ids: estos nombres son para mostrarlos legibles.
  const nombres = {
    id_espacio: nombresPorId(espaciosTodos, 'idEspacio', (e) => e.nombre),
    id_tipo_pago: nombresPorId(tiposPagoTodos, 'idTipoPago', (t) => t.nombre),
    // El cliente de la reserva (en un evento oficial no hay cliente: RN24).
    id_cliente: reserva.idCliente ? { [reserva.idCliente]: reserva.cliente } : {},
  };

  const dibujar = () => {
    const r = reserva;
    const activa = r.estado === 'Pendiente' || r.estado === 'Confirmada';
    // RN24: un evento oficial siempre lleva el nombre de la actividad, aunque sea solo de canchas.
    const conEvento = r.eventoOficial || r.espacios.some((e) => e.tipo !== 'Cancha');
    const porcentaje = r.montoTotal > 0 ? Math.min(100, (r.totalPagado / r.montoTotal) * 100) : 100;
    const acciones = html`
      ${activa && r.saldo > 0 && puede(PERMISOS.pagos) ? html`<button class="boton boton-principal" data-pagar>Registrar un pago</button>` : ''}
      ${activa && puede(PERMISOS.reservas) ? html`<button class="boton" data-modificar>Modificar</button>` : ''}
      ${activa && puede(PERMISOS.reservas) ? html`<button class="boton boton-peligro" data-cancelar-reserva>Cancelar la reserva</button>` : ''}`;

    lugar.innerHTML = String(html`
      <p style="margin-bottom:.5rem"><a href="#/reservas">Reservas</a></p>
      ${cabecera(html`Reserva ${r.idReserva} ${estado(r.estado)}`, `${r.cliente}, ${rango(r.fechaHoraInicio, r.fechaHoraFin)}`, acciones)}
      <div class="columnas">
        <div class="pila">
          <section class="panel">
            <h2>Datos</h2>
            <div class="resumen-reserva">
              ${r.eventoOficial
                ? html`<div class="dato"><span>A nombre de</span><strong>El gremio (evento oficial)</strong></div>`
                : html`<div class="dato"><span>Cliente</span><strong>${r.cliente}</strong></div>`}
              <div class="dato"><span>Fecha</span><strong>${rango(r.fechaHoraInicio, r.fechaHoraFin)}</strong></div>
              <div class="dato"><span>Espacios</span>
                <strong>${r.espacios.map((e, i) => html`${i ? ', ' : ''}<span class="tipo ${claseTipo(e.tipo)}">${e.nombre}</span>`)}</strong></div>
              ${conEvento ? html`
                <div class="dato"><span>${r.eventoOficial ? 'Actividad' : 'Evento'}</span><strong>${r.tipoEvento ?? 'Sin indicar'}</strong></div>
                <div class="dato"><span>Invitados</span><strong>${r.cantidadInvitados ?? 'Sin indicar'}</strong></div>
                <div class="dato"><span>Armado</span><strong>${textoArmado(r)}</strong></div>
                <div class="dato"><span>Decoración</span><strong>${r.llevaDecoracion ? `Sí, desde ${fechaHora(r.ingresoDecoracion)}` : 'No ingresan antes'}</strong></div>`
              : ''}
            </div>
            ${conEvento && r.detalleArmado ? html`<div class="dato"><span>Otros pedidos del armado</span><p>${r.detalleArmado}</p></div>` : ''}
            ${r.idTurnoFijo ? html`<p><span class="etiqueta">fijo</span> Es una semana del <a href="#/turnos-fijos">turno fijo ${r.idTurnoFijo}</a>.</p>` : ''}
            ${r.eventoOficial ? html`<p><span class="etiqueta">oficial</span> Evento oficial del gremio: no va a nombre de un cliente y no se cobra (RN24).</p>` : ''}
            <p class="secundario" style="margin:0">Registrada por ${r.registradaPor} el ${fechaHora(r.fechaRegistro)}.</p>
          </section>

          <section class="panel">
            <div class="panel-titulo"><h2>Pagos</h2></div>
            ${r.pagos.length
              ? html`<div class="tabla-envoltorio"><table>
                  <thead><tr><th>Fecha</th><th>Concepto</th><th>Medios</th><th>Cobró</th><th class="numero">Total</th></tr></thead>
                  <tbody>${r.pagos.map(
                    (p) => html`<tr>
                      <td>${fechaHora(p.fecha)}${p.nroTicket ? html`<br /><span class="secundario">Ticket ${p.nroTicket}</span>` : ''}</td>
                      <td>${p.concepto}</td>
                      <td>${p.detalles.map((d, i) => html`${i ? html`<br />` : ''}${d.tipoPago}: ${plata(d.monto)}`)}</td>
                      <td>${p.registradoPor}</td>
                      <td class="numero"><strong>${plata(p.total)}</strong></td>
                    </tr>`,
                  )}</tbody></table></div>`
              : vacio(r.eventoOficial ? 'Es un evento oficial: no se cobra.' : 'Todavía no hay pagos.')}
            <p class="nota" style="margin:.75rem 0 0">Un pago registrado no se puede modificar ni borrar (RN32).</p>
          </section>

          <section class="panel">
            <div class="panel-titulo"><h2>Historial de cambios</h2><span class="secundario">lo más nuevo, arriba</span></div>
            <p class="nota" style="margin-top:0">Cada cambio de la reserva, de su precio y de sus pagos, con quién lo hizo y cuándo.
              No se puede modificar ni borrar (RN31).</p>
            <div data-historial>${cargando()}</div>
          </section>
        </div>

        <aside class="panel">
          <h2>Cuenta</h2>
          <div class="cuenta-reserva">
            <div><span>Total</span><strong>${plata(r.montoTotal)}</strong></div>
            <div><span>Seña mínima</span><span>${r.seniaRequerida > 0 ? plata(r.seniaRequerida) : 'No lleva'}</span></div>
            <div><span>Pagado</span><span>${plata(r.totalPagado)}</span></div>
            <div class="barra-pago" aria-hidden="true"><span style="width:${porcentaje.toFixed(1)}%"></span></div>
            <div class="total"><span>Saldo</span><span>${plata(r.saldo)}</span></div>
          </div>
          ${r.estado === 'Pendiente'
            ? html`<p class="nota" style="margin-top:.75rem">Espera la seña. ${r.vencePendiente ? `Si no la deja antes del ${fechaHora(r.vencePendiente)}, vence sola.` : ''}
                Hasta entonces no guarda el lugar: otra reserva confirmada puede ocuparlo (RN06).</p>`
            : ''}
          ${r.estado === 'Cancelada' ? html`<p class="nota" style="margin-top:.75rem">Cancelada. Lo pagado no se devuelve (RN09).</p>` : ''}
          ${r.estado === 'Vencida' ? html`<p class="nota" style="margin-top:.75rem">Venció sin seña: el horario quedó libre.</p>` : ''}
        </aside>
      </div>`);

    lugar.querySelector('[data-pagar]')?.addEventListener('click', registrarPago);
    lugar.querySelector('[data-modificar]')?.addEventListener('click', () => modificar());
    lugar.querySelector('[data-cancelar-reserva]')?.addEventListener('click', cancelar);
    cargarHistorial();
  };

  // RN31: el historial se pide cada vez que se dibuja la reserva, así muestra lo último que se hizo.
  const cargarHistorial = async () => {
    const caja = lugar.querySelector('[data-historial]');
    try {
      const filas = await get(`/reservas/${id}/historial`);
      if (caja.isConnected) caja.innerHTML = String(lineaDeTiempo([...filas].reverse(), { nombres }));
    } catch (err) {
      caja.innerHTML = String(html`<p class="secundario">No se pudo cargar el historial: ${err.message}</p>`);
    }
  };

  // ------------------------------------------------------------ cobrar (RN05, RN15, RF17)
  const registrarPago = () => {
    const r = reserva;
    const faltaSenia = r.estado === 'Pendiente' ? Math.max(0, r.seniaRequerida - r.totalPagado) : 0;
    const conceptoInicial = r.estado === 'Pendiente' ? 'Seña' : 'Saldo';
    const montoInicial = r.estado === 'Pendiente' ? faltaSenia || r.saldo : r.saldo;
    const filaMedio = (monto = '') => html`<div class="filas" data-detalle>
      <label class="campo"><span>Medio</span><select name="idTipoPago">${opciones(tiposPago, (t) => t.idTipoPago, (t) => t.nombre, tiposPago[0]?.idTipoPago)}</select></label>
      <label class="campo"><span>Monto ($)</span><input name="monto" data-validar="entero" data-min="1" data-max="100000000" value="${monto}" required placeholder="Solo números" /></label>
    </div>`;

    return abrirVentana({
      titulo: `Registrar un pago de la reserva ${r.idReserva}`,
      contenido: html`<form class="formulario" novalidate>
        <div class="filas">
          <label class="campo"><span>Concepto</span>
            <select name="concepto">${opciones(['Seña', 'Pago a cuenta', 'Saldo'], (c) => c, (c) => c, conceptoInicial)}</select></label>
          <label class="campo"><span>N.º de ticket</span><input name="nroTicket" data-validar="ticket" placeholder="Por ejemplo, 5091" />
            <small>El del talonario. Un ticket no se usa dos veces (RN32).</small></label>
        </div>
        <fieldset><legend>Cómo paga</legend>
          <div class="formulario" data-detalles>${filaMedio(montoInicial)}</div>
          <button type="button" class="boton boton-texto" data-otro-medio style="margin-top:.5rem">Agregar otro medio</button>
        </fieldset>
        <p class="nota" data-resumen-pago></p>
        <div data-error hidden></div>
        <div class="acciones">
          <button type="button" class="boton" data-cancelar>Volver</button>
          <button type="submit" class="boton boton-principal">Registrar el pago</button>
        </div>
      </form>`,
      alAbrir: (ventana, cerrar) => {
        const form = validarEnVivo(ventana.querySelector('form'));
        const resumen = form.querySelector('[data-resumen-pago]');
        const leerDetalles = () =>
          [...form.querySelectorAll('[data-detalle]')].map((fila) => ({
            idTipoPago: Number(fila.querySelector('select').value),
            monto: Number(fila.querySelector('input').value || 0),
          }));
        const actualizarResumen = () => {
          const total = leerDetalles().reduce((s, d) => s + d.monto, 0);
          const despues = r.saldo - total;
          let texto = `Total del pago: ${plata(total)}. Saldo después: ${plata(Math.max(0, despues))}.`;
          if (despues < 0) texto = `El pago supera el saldo (${plata(r.saldo)}).`;
          else if (r.estado === 'Pendiente' && r.totalPagado + total >= r.seniaRequerida) texto += ' Con este pago la reserva queda confirmada.';
          else if (r.estado === 'Pendiente') texto += ` Falta ${plata(r.seniaRequerida - r.totalPagado - total)} para completar la seña.`;
          resumen.textContent = texto;
        };
        form.addEventListener('input', actualizarResumen);
        form.querySelector('[data-otro-medio]').addEventListener('click', () => {
          form.querySelector('[data-detalles]').insertAdjacentHTML('beforeend', String(filaMedio()));
          const filas = form.querySelectorAll('[data-detalle]');
          filas[filas.length - 1].querySelector('select').selectedIndex = Math.min(1, tiposPago.length - 1);
          filas[filas.length - 1].querySelector('input').focus();
        });
        actualizarResumen();
        form.addEventListener('submit', async (e) => {
          e.preventDefault();
          const caja = form.querySelector('[data-error]');
          limpiarError(caja);
          if (!formularioValido(form)) return mostrarError(caja, { message: 'Revisá los datos marcados en rojo.' });
          const v = leerFormulario(form);
          const detalles = leerDetalles().filter((d) => d.monto > 0);
          if (!detalles.length) return mostrarError(caja, { message: 'Indicá el monto.' });
          // Un pago es plata que entra y no se puede corregir después (RN32): se confirma antes.
          const total = detalles.reduce((s, d) => s + d.monto, 0);
          const medios = detalles.map((d) => `${tiposPago.find((t) => t.idTipoPago === d.idTipoPago)?.nombre}: ${plata(d.monto)}`).join(', ');
          const si = await confirmar({
            titulo: 'Confirmar el pago',
            texto: `${v.concepto} de ${plata(total)} (${medios})${v.nroTicket ? `, ticket ${v.nroTicket}` : ''}. ` +
              'El pago queda a tu nombre y no se puede modificar ni borrar. ¿Lo registro?',
            boton: 'Registrar el pago',
          });
          if (!si) return;
          try {
            const antes = reserva.estado;
            reserva = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
              post(`/reservas/${r.idReserva}/pagos`, { concepto: v.concepto, nroTicket: v.nroTicket || null, detalles }),
            );
            cerrar(true);
            avisar(antes === 'Pendiente' && reserva.estado === 'Confirmada' ? 'Pago registrado. La reserva quedó confirmada.' : 'Pago registrado.');
            dibujar();
          } catch (err) {
            mostrarErrorEnFormulario(form, caja, err);
          }
        });
      },
    });
  };

  // ------------------------------------------------------------ modificar (RF10)
  // Con otraFecha: es lo que se le ofrece a quien ya pagó y no puede venir, en vez de cancelar
  // (RN09: lo pagado no se devuelve, pero queda en la reserva si se pasa a otra fecha).
  const modificar = ({ otraFecha = false } = {}) => {
    const r = reserva;
    const inicio = leerFecha(r.fechaHoraInicio);
    const fin = leerFecha(r.fechaHoraFin);
    const deco = r.ingresoDecoracion ? leerFecha(r.ingresoDecoracion) : null;
    const conEvento = r.eventoOficial || r.espacios.some((e) => e.tipo !== 'Cancha');
    return abrirVentana({
      titulo: otraFecha ? `Pasar la reserva ${r.idReserva} a otra fecha` : `Modificar la reserva ${r.idReserva}`,
      ancho: 'ancha',
      contenido: html`<form class="formulario" novalidate>
        ${otraFecha
          ? html`<p class="secundario">Elegí la fecha y el horario nuevos. Lo pagado (${plata(r.totalPagado)}) queda en la reserva (RN09),
              y se vuelve a controlar que el horario esté libre (RN01).</p>`
          : html`<p class="secundario">Los espacios y el cliente no se cambian: para eso, cancelala y registrá otra. Si cambia el horario,
              se vuelve a controlar que esté libre (RN01).</p>`}
        ${camposHorario({ fecha: isoDia(inicio), desde: hora(inicio), hasta: hora(fin) })}
        ${conEvento ? html`<div class="filas">
            <label class="campo"><span>${r.eventoOficial ? 'Nombre de la actividad' : 'Tipo de evento'}</span><input name="tipoEvento" maxlength="60" data-validar="texto" value="${r.tipoEvento ?? ''}" ${r.eventoOficial ? 'required' : ''} /></label>
            <label class="campo"><span>Invitados</span><input name="cantidadInvitados" data-validar="entero" data-min="1" data-max="5000" value="${r.cantidadInvitados ?? ''}" placeholder="Solo números" /></label>
          </div>
          <h3 class="subtitulo">Armado</h3>
          ${camposArmado(r)}
          <h3 class="subtitulo">Decoración</h3>
          ${camposDecoracion({ lleva: r.llevaDecoracion, fecha: deco ? isoDia(deco) : '', hora: deco ? hora(deco) : '' })}`
        : ''}
        <div data-error hidden></div>
        <div class="acciones">
          <button type="button" class="boton" data-cancelar>Volver</button>
          <button type="submit" class="boton boton-principal">Guardar los cambios</button>
        </div>
      </form>`,
      alAbrir: (ventana, cerrar) => {
        const form = validarEnVivo(ventana.querySelector('form'));
        if (conEvento) engancharArmadoYDecoracion(form, () => r.espacios.reduce((s, e) => s + (espaciosTodos.find((x) => x.idEspacio === e.idEspacio)?.capacidad ?? 0), 0) || null);
        leerHorario(form);
        form.addEventListener('input', () => leerHorario(form));
        form.addEventListener('submit', async (e) => {
          e.preventDefault();
          const caja = form.querySelector('[data-error]');
          limpiarError(caja);
          const horario = leerHorario(form);
          if (!horario) return mostrarError(caja, { message: 'Completá la fecha y el horario.' });
          if (!formularioValido(form)) return mostrarError(caja, { message: 'Revisá los datos marcados en rojo.' });
          const v = leerFormulario(form);
          const armado = conEvento ? leerArmadoYDecoracion(v) : leerArmadoYDecoracion({});
          if ((armado.cantidadMesas === null) !== (armado.sillasPorMesa === null))
            return mostrarError(caja, { message: 'En el armado, elegí las dos cosas: cuántas mesas y cuántas sillas por mesa (RN28).' });
          try {
            reserva = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
              put(`/reservas/${r.idReserva}`, {
                fechaHoraInicio: horario.inicio,
                fechaHoraFin: horario.fin,
                tipoEvento: conEvento ? v.tipoEvento || null : null,
                cantidadInvitados: conEvento && v.cantidadInvitados ? Number(v.cantidadInvitados) : null,
                ...armado,
              }),
            );
            cerrar(true);
            const cambioElPrecio = reserva.montoTotal !== r.montoTotal ? ` El total pasó de ${plata(r.montoTotal)} a ${plata(reserva.montoTotal)}.` : '';
            avisar((otraFecha ? `Reserva pasada al ${rango(reserva.fechaHoraInicio, reserva.fechaHoraFin)}.` : 'Reserva modificada.') + cambioElPrecio);
            dibujar();
          } catch (err) {
            mostrarErrorEnFormulario(form, caja, err);
            if (err.regla === 'RN01' && err.datos?.conflictos?.length) {
              caja.querySelector('.error').insertAdjacentHTML(
                'beforeend',
                String(html`<ul>${err.datos.conflictos.map((c) => html`<li>${c.espacio}: reserva ${c.idReserva}, ${rango(c.fechaHoraInicio, c.fechaHoraFin)}</li>`)}</ul>`),
              );
            }
          }
        });
      },
    });
  };

  // ------------------------------------------------------------ cancelar (RF11, RN09)
  // RN09 (29/11/2026): lo pagado no se devuelve, ni la seña ni el saldo. Si ya pagó algo, antes de
  // cancelar se ofrece pasar la reserva a otra fecha, que es lo que hace el complejo.
  const cancelar = async () => {
    const r = reserva;
    let eleccion;
    if (r.totalPagado > 0) {
      eleccion = await abrirVentana({
        titulo: 'Cancelar la reserva',
        contenido: html`<p class="confirmacion">Ya se pagaron ${plata(r.totalPagado)} de esta reserva, y el complejo no devuelve lo
            pagado: si se cancela, se pierde (RN09).</p>
          <p class="confirmacion">Si no pueden venir, lo que se ofrece es <strong>pasar la reserva a otra fecha</strong>: lo pagado
            queda en la reserva.</p>
          <div class="acciones">
            <button type="button" class="boton" data-cancelar>Volver</button>
            <button type="button" class="boton boton-principal" data-otra-fecha>Pasar a otra fecha</button>
            <button type="button" class="boton boton-peligro" data-cancelar-igual>Cancelar igual</button>
          </div>`,
        alAbrir: (v, cerrar) => {
          v.querySelector('[data-otra-fecha]').addEventListener('click', () => cerrar('otra-fecha'));
          v.querySelector('[data-cancelar-igual]').addEventListener('click', () => cerrar('cancelar'));
        },
      });
    } else {
      eleccion = 'cancelar';
    }
    if (eleccion === 'otra-fecha') return modificar({ otraFecha: true });
    if (eleccion !== 'cancelar') return;
    // RN31: quién la cancela queda en el historial; el motivo, si lo escriben.
    const confirmacion = await confirmarConMotivo({
      titulo: 'Cancelar la reserva',
      texto: r.totalPagado > 0
        ? `La reserva ${r.idReserva} de ${r.cliente} se cancela, el horario queda libre y lo pagado (${plata(r.totalPagado)}) no se devuelve.`
        : `La reserva ${r.idReserva} de ${r.cliente} se cancela y el horario queda libre.`,
      boton: 'Cancelar la reserva',
      peligro: true,
      ayuda: 'Por ejemplo: «Avisó por teléfono que no viene». Queda en el historial con tu usuario.',
    });
    if (!confirmacion) return;
    try {
      reserva = await borrar(`/reservas/${r.idReserva}${consulta({ motivo: confirmacion.motivo })}`);
      avisar('Reserva cancelada.');
      dibujar();
    } catch (err) {
      avisar(err.message, 'error');
    }
  };

  dibujar();
}
