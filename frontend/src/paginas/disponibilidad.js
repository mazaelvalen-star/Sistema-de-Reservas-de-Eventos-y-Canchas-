// Disponibilidad (RF06): qué espacios están libres en un horario. Sirve para contestar una
// consulta por teléfono y para ofrecer otro espacio cuando el pedido está ocupado.

import { consulta, get } from '../api.js';
import { camposHorario, claseTipo, leerHorario, ordenarEspacios } from '../componentes.js';
import { isoDia, nombreTipo, rango } from '../formato.js';
import { html } from '../html.js';
import { cabecera } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { cargando, leerFormulario, mostrarError, opciones, vacio } from '../ui.js';

const tipos = ['Salon', 'Quincho', 'Cantina', 'Cancha'];

export default async function disponibilidad(lugar) {
  lugar.innerHTML = String(html`
    ${cabecera('Disponibilidad', 'Elegí un día y un horario para ver qué espacios están libres. Las reservas que esperan la seña no ocupan el lugar (RN06).')}
    <form class="panel formulario" novalidate>
      ${camposHorario({ fecha: isoDia(new Date()) })}
      <div class="filas">
        <label class="campo"><span>Tipo de espacio</span>
          <select name="tipo">${opciones(tipos, (t) => t, (t) => nombreTipo[t], '', 'Todos')}</select></label>
      </div>
      <div class="acciones" style="justify-content:flex-start"><button class="boton boton-principal" type="submit">Ver qué está libre</button></div>
    </form>
    <div data-resultado style="margin-top:1.25rem"></div>`);

  const form = lugar.querySelector('form');
  const resultado = lugar.querySelector('[data-resultado]');
  form.addEventListener('input', () => leerHorario(form));

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const horario = leerHorario(form);
    if (!horario) {
      mostrarError(resultado, { message: 'Completá la fecha y el horario.' });
      return;
    }
    const { tipo } = leerFormulario(form);
    resultado.innerHTML = String(cargando());
    try {
      const [libres, todos, reservas] = await Promise.all([
        get(`/espacios/disponibles${consulta({ inicio: horario.inicio, fin: horario.fin, tipo })}`),
        get(`/espacios${consulta({ tipo, soloHabilitados: true })}`),
        get(`/reservas${consulta({ desde: horario.inicio, hasta: horario.fin, estado: 'Confirmada' })}`),
      ]);
      const idsLibres = new Set(libres.map((x) => x.idEspacio));
      const ocupados = ordenarEspacios(todos.filter((x) => !idsLibres.has(x.idEspacio)));
      const fecha = horario.inicio.slice(0, 10);
      const desde = horario.inicio.slice(11, 16);
      const hasta = horario.fin.slice(11, 16);
      const quien = (espacio) => reservas.find((r) => r.espacios.includes(espacio.nombre));

      resultado.innerHTML = String(html`<div class="columnas">
        <section class="panel">
          <h2>Libres ${rango(horario.inicio, horario.fin)}</h2>
          ${libres.length
            ? html`<ul class="lista-espacios">${ordenarEspacios(libres).map(
                (x) => html`<li class="opcion-espacio ${claseTipo(x.tipo)}" style="cursor:default">
                  <span></span>
                  <span><strong>${x.nombre}</strong><br /><span class="secundario">${nombreTipo[x.tipo]}, hasta ${x.capacidad} personas</span></span>
                  ${puede(PERMISOS.reservas)
                    ? html`<a class="boton boton-chico boton-principal" href="#/reservas/nueva${consulta({ espacio: x.idEspacio, fecha, desde, hasta })}">Reservar</a>`
                    : html`<span class="libre">Libre</span>`}
                </li>`,
              )}</ul>`
            : vacio('No hay espacios libres en ese horario. Probá con otro día u otra hora.')}
        </section>
        <section class="panel">
          <h2>Ocupados</h2>
          ${ocupados.length
            ? html`<ul class="lista-espacios">${ocupados.map((x) => {
                const r = quien(x);
                return html`<li class="opcion-espacio ocupado ${claseTipo(x.tipo)}" style="cursor:default">
                  <span></span>
                  <span><strong>${x.nombre}</strong>${r ? html`<br /><a class="secundario" href="#/reservas/${r.idReserva}">${r.cliente}, ${rango(r.fechaHoraInicio, r.fechaHoraFin)}</a>` : ''}</span>
                  <span class="no-libre">Ocupado</span>
                </li>`;
              })}</ul>`
            : vacio('Ninguno está ocupado en ese horario.')}
        </section>
      </div>`);
    } catch (err) {
      mostrarError(resultado, err);
    }
  });

}
