// Inicio: lo que pasa hoy en el complejo, lo que viene esta semana y las reservas que
// todavía esperan la seña (RN05: sin seña no se reserva; vencen a las 72 horas, C12).

import { consulta, get } from '../api.js';
import { espaciosConTipo } from '../componentes.js';
import { diaCorto, diaLargo, fechaApi, fechaHora, hora, isoDia, leerFecha, mismoDia, plata, sumarDias } from '../formato.js';
import { html } from '../html.js';
import { cabecera } from '../navegacion.js';
import { PERMISOS, puede, usuario } from '../sesion.js';
import { cargando, estado, vacio } from '../ui.js';

const conMayuscula = (t) => t.charAt(0).toUpperCase() + t.slice(1);

export default async function inicio(lugar) {
  lugar.innerHTML = String(cargando());
  const hoy = new Date();
  const desde = new Date(hoy.getFullYear(), hoy.getMonth(), hoy.getDate());
  const hasta = sumarDias(desde, 8);

  const [reservas, espacios, turnos] = await Promise.all([
    get(`/reservas${consulta({ desde: fechaApi(desde), hasta: fechaApi(hasta) })}`),
    get('/espacios'),
    get('/turnos-fijos'),
  ]);

  const vigentes = reservas
    .filter((r) => r.estado === 'Confirmada' || r.estado === 'Pendiente')
    .sort((a, b) => leerFecha(a.fechaHoraInicio) - leerFecha(b.fechaHoraInicio));
  const deHoy = vigentes.filter((r) => mismoDia(leerFecha(r.fechaHoraInicio), hoy));
  const manana = sumarDias(desde, 1);
  const proximas = vigentes.filter((r) => leerFecha(r.fechaHoraInicio) >= manana);
  const pendientes = vigentes.filter((r) => r.estado === 'Pendiente');

  // El vencimiento de cada pendiente está en el detalle de la reserva.
  const detalles = await Promise.all(pendientes.slice(0, 12).map((r) => get(`/reservas/${r.idReserva}`)));

  const fila = (r) => html`<li>
    <span class="horario">${hora(leerFecha(r.fechaHoraInicio))} a ${hora(leerFecha(r.fechaHoraFin))}</span>
    <span><a href="#/reservas/${r.idReserva}">${r.cliente}</a><br /><span class="secundario">${espaciosConTipo(r.espacios, espacios)}</span></span>
    ${estado(r.estado)}
  </li>`;

  const porDia = new Map();
  for (const r of proximas) {
    const clave = isoDia(leerFecha(r.fechaHoraInicio));
    if (!porDia.has(clave)) porDia.set(clave, []);
    porDia.get(clave).push(r);
  }

  const u = usuario();
  const nombre = u?.empleado?.split(', ')[1] ?? u?.nombreUsuario;

  lugar.innerHTML = String(html`
    ${cabecera(
      conMayuscula(diaLargo(hoy)),
      `Hola, ${nombre}. Esto es lo que pasa hoy en el complejo y lo que viene en la semana.`,
      html`<a class="boton" href="#/agenda">Ver la agenda</a>
        ${puede(PERMISOS.reservas) ? html`<a class="boton boton-principal" href="#/reservas/nueva">Nueva reserva</a>` : ''}`,
    )}

    <div class="numeros">
      <a class="numero-grande" href="#/agenda"><strong>${deHoy.length}</strong><span>${deHoy.length === 1 ? 'reserva hoy' : 'reservas hoy'}</span></a>
      <a class="numero-grande" href="#/reservas"><strong>${proximas.length}</strong><span>en los próximos 7 días</span></a>
      <a class="numero-grande aviso-pendiente" href="#/reservas?estado=Pendiente"><strong>${pendientes.length}</strong><span>esperan la seña</span></a>
      <a class="numero-grande" href="#/turnos-fijos"><strong>${turnos.length}</strong><span>${turnos.length === 1 ? 'turno fijo activo' : 'turnos fijos activos'}</span></a>
    </div>

    <div class="columnas">
      <div class="pila">
        <section class="panel">
          <h2>Hoy</h2>
          ${deHoy.length
            ? html`<ul class="dia-lista">${deHoy.map(fila)}</ul>`
            : vacio('Hoy no hay reservas.', puede(PERMISOS.reservas) ? html`<a class="boton" href="#/reservas/nueva">Cargar una</a>` : '')}
        </section>
        <section class="panel">
          <h2>Los próximos días</h2>
          ${porDia.size
            ? html`${[...porDia.entries()].map(
                ([dia, lista]) => html`<h3 style="margin-top:.9rem">${conMayuscula(diaCorto(leerFecha(dia)))}</h3>
                  <ul class="dia-lista">${lista.map(fila)}</ul>`,
              )}`
            : vacio('No hay reservas en los próximos 7 días.')}
        </section>
      </div>
      <section class="panel">
        <h2>Esperan la seña</h2>
        <p class="secundario">Si no dejan la seña antes del vencimiento, la reserva vence sola y el horario sigue libre.</p>
        ${detalles.length
          ? html`<ul class="dia-lista">${detalles.map(
              (d) => html`<li style="grid-template-columns:1fr auto">
                <span><a href="#/reservas/${d.idReserva}">${d.cliente}</a><br />
                  <span class="secundario">${fechaHora(d.fechaHoraInicio)}. Seña: ${plata(d.seniaRequerida)}</span></span>
                <span class="secundario">${d.vencePendiente ? `vence ${fechaHora(d.vencePendiente)}` : ''}</span>
              </li>`,
            )}</ul>`
          : vacio('Ninguna reserva espera la seña.')}
      </section>
    </div>`);
}
