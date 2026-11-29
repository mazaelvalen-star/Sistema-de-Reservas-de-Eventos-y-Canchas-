// Detalle de una reserva: sus datos, la cuenta (total, seña, pagado y saldo) y los pagos.
// Desde acá se cobra (RF17), se modifica el horario o los datos del evento (RF10) y se cancela
// (RF11, RN09: quien cancela pierde la seña).

import { get, post, put, borrar } from '../api.js';
import { camposHorario, claseTipo, leerHorario } from '../componentes.js';
import { aApi, fechaHora, hora, isoDia, leerFecha, plata, rango } from '../formato.js';
import { html } from '../html.js';
import { cabecera } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import {
  abrirVentana,
  avisar,
  cargando,
  confirmar,
  estado,
  leerFormulario,
  limpiarError,
  mientrasEspera,
  mostrarError,
  opciones,
  vacio,
} from '../ui.js';

export default async function reservaDetalle(lugar, { parametros }) {
  lugar.innerHTML = String(cargando());
  const id = parametros[0];
  let reserva = await get(`/reservas/${id}`);
  const tiposPago = await get('/tipos-pago?soloActivos=true');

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
                <div class="dato"><span>Ingreso para decorar</span><strong>${r.ingresoDecoracion ? fechaHora(r.ingresoDecoracion) : 'Sin indicar'}</strong></div>`
              : ''}
            </div>
            ${conEvento && r.detalleArmado ? html`<div class="dato"><span>Armado</span><p>${r.detalleArmado}</p></div>` : ''}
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
  };

  // ------------------------------------------------------------ cobrar (RN05, RN15, RF17)
  const registrarPago = () => {
    const r = reserva;
    const faltaSenia = r.estado === 'Pendiente' ? Math.max(0, r.seniaRequerida - r.totalPagado) : 0;
    const conceptoInicial = r.estado === 'Pendiente' ? 'Seña' : 'Saldo';
    const montoInicial = r.estado === 'Pendiente' ? faltaSenia || r.saldo : r.saldo;
    const filaMedio = (monto = '') => html`<div class="filas" data-detalle>
      <label class="campo"><span>Medio</span><select name="idTipoPago">${opciones(tiposPago, (t) => t.idTipoPago, (t) => t.nombre, tiposPago[0]?.idTipoPago)}</select></label>
      <label class="campo"><span>Monto</span><input name="monto" type="number" min="1" step="1" inputmode="numeric" value="${monto}" required /></label>
    </div>`;

    return abrirVentana({
      titulo: `Registrar un pago de la reserva ${r.idReserva}`,
      contenido: html`<form class="formulario" novalidate>
        <div class="filas">
          <label class="campo"><span>Concepto</span>
            <select name="concepto">${opciones(['Seña', 'Pago a cuenta', 'Saldo'], (c) => c, (c) => c, conceptoInicial)}</select></label>
          <label class="campo"><span>N.º de ticket</span><input name="nroTicket" maxlength="30" placeholder="Opcional" /></label>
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
        const form = ventana.querySelector('form');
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
          const v = leerFormulario(form);
          const detalles = leerDetalles().filter((d) => d.monto > 0);
          if (!detalles.length) return mostrarError(caja, { message: 'Indicá el monto.' });
          try {
            const antes = reserva.estado;
            reserva = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
              post(`/reservas/${r.idReserva}/pagos`, { concepto: v.concepto, nroTicket: v.nroTicket || null, detalles }),
            );
            cerrar(true);
            avisar(antes === 'Pendiente' && reserva.estado === 'Confirmada' ? 'Pago registrado. La reserva quedó confirmada.' : 'Pago registrado.');
            dibujar();
          } catch (err) {
            mostrarError(caja, err);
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
            <label class="campo"><span>${r.eventoOficial ? 'Nombre de la actividad' : 'Tipo de evento'}</span><input name="tipoEvento" maxlength="60" value="${r.tipoEvento ?? ''}" ${r.eventoOficial ? 'required' : ''} /></label>
            <label class="campo"><span>Invitados</span><input name="cantidadInvitados" type="number" min="1" max="5000" value="${r.cantidadInvitados ?? ''}" /></label>
            <label class="campo"><span>Ingreso para decorar</span><input name="decoracionFecha" type="date" value="${deco ? isoDia(deco) : ''}" /></label>
            <label class="campo"><span>Hora de ingreso</span><input name="decoracionHora" type="time" step="1800" value="${deco ? hora(deco) : ''}" /></label>
          </div>
          <label class="campo"><span>Cómo quieren el armado</span><textarea name="detalleArmado" maxlength="500">${r.detalleArmado ?? ''}</textarea></label>`
        : ''}
        <div data-error hidden></div>
        <div class="acciones">
          <button type="button" class="boton" data-cancelar>Volver</button>
          <button type="submit" class="boton boton-principal">Guardar los cambios</button>
        </div>
      </form>`,
      alAbrir: (ventana, cerrar) => {
        const form = ventana.querySelector('form');
        leerHorario(form);
        form.addEventListener('input', () => leerHorario(form));
        form.addEventListener('submit', async (e) => {
          e.preventDefault();
          const caja = form.querySelector('[data-error]');
          limpiarError(caja);
          const horario = leerHorario(form);
          if (!horario) return mostrarError(caja, { message: 'Completá la fecha y el horario.' });
          const v = leerFormulario(form);
          try {
            reserva = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
              put(`/reservas/${r.idReserva}`, {
                fechaHoraInicio: horario.inicio,
                fechaHoraFin: horario.fin,
                tipoEvento: conEvento ? v.tipoEvento || null : null,
                cantidadInvitados: conEvento && v.cantidadInvitados ? Number(v.cantidadInvitados) : null,
                detalleArmado: conEvento ? v.detalleArmado || null : null,
                ingresoDecoracion: conEvento && v.decoracionFecha && v.decoracionHora ? aApi(v.decoracionFecha, v.decoracionHora) : null,
              }),
            );
            cerrar(true);
            avisar(otraFecha ? `Reserva pasada al ${rango(reserva.fechaHoraInicio, reserva.fechaHoraFin)}.` : 'Reserva modificada.');
            dibujar();
          } catch (err) {
            mostrarError(caja, err);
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
      const texto = `La reserva ${r.idReserva} de ${r.cliente} se cancela y el horario queda libre.`;
      eleccion = (await confirmar({ titulo: 'Cancelar la reserva', texto, boton: 'Cancelar la reserva', peligro: true })) ? 'cancelar' : null;
    }
    if (eleccion === 'otra-fecha') return modificar({ otraFecha: true });
    if (eleccion !== 'cancelar') return;
    try {
      reserva = await borrar(`/reservas/${r.idReserva}`);
      avisar('Reserva cancelada.');
      dibujar();
    } catch (err) {
      avisar(err.message, 'error');
    }
  };

  dibujar();
}
