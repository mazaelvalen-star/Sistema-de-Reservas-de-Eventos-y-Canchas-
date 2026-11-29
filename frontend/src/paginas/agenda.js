// Agenda: una fila por espacio y una columna por día, como la planilla de turnos. Arranca hoy y
// muestra siete días. Están las reservas confirmadas y las que esperan la seña. Tocar un hueco
// abre una reserva nueva con ese espacio y ese día.

import { consulta, get } from '../api.js';
import { claseTipo, ordenarEspacios } from '../componentes.js';
import { diaCorto, fechaApi, hora, isoDia, leerFecha, mismoDia, nombreTipo, sumarDias } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { cargando } from '../ui.js';

const nombresDias = ['Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado'];

export default async function agenda(lugar, { consulta: parametros }) {
  lugar.innerHTML = String(cargando());
  const hoy = new Date();
  const pedido = parametros.get('desde') ? leerFecha(parametros.get('desde')) : hoy;
  const primero = new Date(pedido.getFullYear(), pedido.getMonth(), pedido.getDate());
  const siguiente = sumarDias(primero, 7);
  const dias = Array.from({ length: 7 }, (_, i) => sumarDias(primero, i));

  const [espacios, reservas] = await Promise.all([
    get('/espacios'),
    get(`/reservas${consulta({ desde: fechaApi(primero), hasta: fechaApi(siguiente) })}`),
  ]);

  const activas = reservas.filter((r) => r.estado === 'Confirmada' || r.estado === 'Pendiente');
  const usados = new Set(activas.flatMap((r) => r.espacios));
  const filas = ordenarEspacios(espacios).filter((e) => e.habilitado || usados.has(e.nombre));
  const puedeReservar = puede(PERMISOS.reservas);

  const ficha = (r) => {
    const inicio = leerFecha(r.fechaHoraInicio);
    const fin = leerFecha(r.fechaHoraFin);
    const clases = ['ficha', r.estado === 'Pendiente' ? 'ficha-pendiente' : '', r.idTurnoFijo ? 'ficha-fijo' : '']
      .filter(Boolean)
      .join(' ');
    const titulo = `${r.cliente}, de ${hora(inicio)} a ${hora(fin)}${r.estado === 'Pendiente' ? ' (espera la seña)' : ''}`;
    return html`<a class="${clases}" href="#/reservas/${r.idReserva}" title="${titulo}">
      <strong>${hora(inicio)} a ${hora(fin)}</strong>${r.cliente}${r.idTurnoFijo ? html` <span class="etiqueta">fijo</span>` : ''}
    </a>`;
  };

  const celda = (espacio, dia) => {
    const delDia = activas
      .filter((r) => r.espacios.includes(espacio.nombre) && mismoDia(leerFecha(r.fechaHoraInicio), dia))
      .sort((a, b) => leerFecha(a.fechaHoraInicio) - leerFecha(b.fechaHoraInicio));
    const clases = ['tablero-celda', mismoDia(dia, hoy) ? 'hoy' : '', espacio.habilitado ? '' : 'cerrado'].filter(Boolean).join(' ');
    const pasado = isoDia(dia) < isoDia(hoy);
    return html`<div class="${clases}">
      ${puedeReservar && espacio.habilitado && !pasado
        ? html`<button type="button" class="agregar-en-celda" data-espacio="${espacio.idEspacio}" data-dia="${isoDia(dia)}"
            aria-label="Reservar ${espacio.nombre} el ${diaCorto(dia)}">+ Reservar</button>`
        : ''}
      ${delDia.map(ficha)}
    </div>`;
  };

  const titulo = `Del ${diaCorto(primero)} al ${diaCorto(dias[6])}`;

  lugar.innerHTML = String(html`
    ${cabecera(
      'Agenda',
      'Cada fila es un espacio y cada columna, un día. Las reservas con borde punteado todavía esperan la seña.',
      html`<div class="agenda-navegacion">
        <button type="button" class="boton" data-desde="${isoDia(sumarDias(primero, -7))}">7 días antes</button>
        <button type="button" class="boton" data-desde="${isoDia(hoy)}">Hoy</button>
        <button type="button" class="boton" data-desde="${isoDia(siguiente)}">7 días después</button>
      </div>`,
    )}
    <h2 class="agenda-semana" style="text-align:left;margin-bottom:.75rem">${titulo}</h2>
    <div class="tablero" role="region" aria-label="Agenda de la semana" tabindex="0">
      <div class="tablero-grilla">
        <div class="tablero-esquina">Espacio</div>
        ${dias.map(
          (d) => html`<div class="tablero-dia ${mismoDia(d, hoy) ? 'hoy' : ''}">${nombresDias[d.getDay()]}<small>${d.getDate()}/${d.getMonth() + 1}${mismoDia(d, hoy) ? ', hoy' : ''}</small></div>`,
        )}
        ${filas.map(
          (e) => html`<div class="tablero-espacio ${claseTipo(e.tipo)}">
              <strong>${e.nombre}</strong>
              <span>${nombreTipo[e.tipo]}${e.habilitado ? '' : ', deshabilitado'}</span>
            </div>
            ${dias.map((d) => celda(e, d))}`,
        )}
      </div>
    </div>
    <div class="referencias">
      <span class="referencia"><i></i>Confirmada</span>
      <span class="referencia"><i class="pendiente"></i>Espera la seña</span>
      <span class="referencia"><span class="etiqueta">fijo</span>Semana de un turno fijo</span>
      <span class="referencia tipo tipo-salon">Salón</span>
      <span class="referencia tipo tipo-quincho">Quincho</span>
      <span class="referencia tipo tipo-cantina">Cantina</span>
      <span class="referencia tipo tipo-cancha">Cancha</span>
    </div>`);

  lugar.querySelectorAll('[data-desde]').forEach((b) =>
    b.addEventListener('click', () => ir(`/agenda?desde=${b.dataset.desde}`)),
  );
  lugar.querySelectorAll('.agregar-en-celda').forEach((b) =>
    b.addEventListener('click', () => ir(`/reservas/nueva?espacio=${b.dataset.espacio}&fecha=${b.dataset.dia}`)),
  );
}
