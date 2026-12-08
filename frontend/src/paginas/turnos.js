// Turnos fijos (RN22): un cliente juega en la misma cancha, el mismo día y a la misma hora todas
// las semanas, hasta que deja de venir. Cada semana es una reserva que se paga cuando juegan.
// Un cliente dado de baja no puede tener turnos nuevos (RN11). Antes de registrar el turno se
// pregunta, porque reserva varias semanas de una vez (corrección de la cátedra, 01/12/2026).

import { borrar, get, post } from '../api.js';
import { buscadorDeClientes, camposHorario, leerHorario, nombreCliente } from '../componentes.js';
import { fechaCorta, fechaHora, isoDia, rango } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { abrirVentana, avisar, cargando, confirmar, limpiarError, mientrasEspera, mostrarError, opciones, vacio } from '../ui.js';
import { editarCliente } from './clientes.js';

function nuevoTurno(canchas) {
  let cliente = null;
  return abrirVentana({
    titulo: 'Nuevo turno fijo',
    ancho: 'ancha',
    contenido: html`<form class="formulario" novalidate>
      <div class="campo"><span>Cliente</span><div data-cliente></div></div>
      <label class="campo"><span>Cancha</span>
        <select name="idEspacio" required>${opciones(canchas, (c) => c.idEspacio, (c) => c.nombre, '', 'Elegí la cancha')}</select></label>
      <p class="secundario" style="margin:0">El primer turno. Desde ahí se repite cada semana, el mismo día y a la misma hora.</p>
      ${camposHorario({ fecha: isoDia(new Date()), desde: '21:00', hasta: '22:00', paso: 3600 })}
      <p class="nota">Si alguna de las semanas ya está ocupada, el turno no se crea y se avisa con qué reserva choca (RN22).</p>
      <div data-error hidden></div>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">Registrar el turno fijo</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = ventana.querySelector('form');
      buscadorDeClientes(form.querySelector('[data-cliente]'), {
        alElegir: (c) => {
          cliente = c;
        },
        alCrear: () => editarCliente(),
      });
      form.addEventListener('input', () => leerHorario(form));
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const caja = form.querySelector('[data-error]');
        limpiarError(caja);
        const horario = leerHorario(form);
        if (!cliente) return mostrarError(caja, { message: 'Elegí el cliente.' });
        if (!form.elements.idEspacio.value) return mostrarError(caja, { message: 'Elegí la cancha.' });
        if (!horario) return mostrarError(caja, { message: 'Completá el día y el horario del primer turno.' });
        const cancha = canchas.find((c) => String(c.idEspacio) === form.elements.idEspacio.value);
        const si = await confirmar({
          titulo: 'Registrar el turno fijo',
          texto: `${nombreCliente(cliente)} en ${cancha?.nombre ?? 'la cancha'}: ${rango(horario.inicio, horario.fin)}, ` +
            'y después todas las semanas, el mismo día y a la misma hora. Se reservan ya las próximas semanas. ¿Lo registro?',
          boton: 'Registrar el turno fijo',
        });
        if (!si) return;
        try {
          const turno = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            post('/turnos-fijos', {
              idCliente: cliente.idCliente,
              idEspacio: Number(form.elements.idEspacio.value),
              primerInicio: horario.inicio,
              primerFin: horario.fin,
            }),
          );
          avisar(`Turno fijo de ${turno.cliente} registrado: ${turno.semanasReservadas} semanas reservadas.`);
          cerrar(turno);
        } catch (err) {
          mostrarError(caja, err);
          const conflictos = err.datos?.conflictos ?? (Array.isArray(err.datos) ? err.datos : []);
          if (conflictos.length) {
            caja.querySelector('.error').insertAdjacentHTML(
              'beforeend',
              String(html`<ul>${conflictos.map((c) => html`<li>Reserva ${c.idReserva}: ${rango(c.fechaHoraInicio, c.fechaHoraFin)}</li>`)}</ul>`),
            );
          }
        }
      });
    },
  });
}

export default async function turnos(lugar, { consulta }) {
  const todos = consulta.get('todos') === '1';
  lugar.innerHTML = String(cargando());
  const [lista, espacios] = await Promise.all([get(`/turnos-fijos?soloActivos=${!todos}`), get('/espacios?tipo=Cancha&soloHabilitados=true')]);
  const gestiona = puede(PERMISOS.reservas);

  lugar.innerHTML = String(html`
    ${cabecera(
      'Turnos fijos',
      'Clientes que juegan todas las semanas en la misma cancha. Cada semana es una reserva: se cobra cuando juegan, y si una semana no vienen se cancela solo esa.',
      gestiona ? html`<button class="boton boton-principal" data-nuevo>Nuevo turno fijo</button>` : '',
    )}
    <div class="filtros">
      <label class="tilde"><input type="checkbox" data-todos ${todos ? 'checked' : ''} /> Mostrar también los dados de baja</label>
    </div>
    ${lista.length
      ? html`<div class="tabla-envoltorio"><table>
          <thead><tr><th>Cliente</th><th>Cancha</th><th>Cuándo</th><th>Próximo turno</th><th class="numero">Semanas reservadas</th><th>Estado</th>${gestiona ? html`<th></th>` : ''}</tr></thead>
          <tbody>${lista.map(
            (t) => html`<tr>
              <td><strong>${t.cliente}</strong><br /><span class="secundario">Registrado por ${t.registradoPor}</span></td>
              <td><span class="tipo tipo-cancha">${t.espacio}</span></td>
              <td>Los ${t.diaSemana}, de ${t.horaInicio} a ${t.horaFin}<br /><span class="secundario">Desde el ${fechaCorta(t.primerInicio.slice(0, 10))}</span></td>
              <td>${t.proximoTurno ? fechaHora(t.proximoTurno) : 'Ninguno'}</td>
              <td class="numero">${t.semanasReservadas}</td>
              <td>${t.fechaBaja ? html`<span class="estado estado-cancelada">De baja desde el ${fechaCorta(t.fechaBaja)}</span>` : html`<span class="estado estado-confirmada">Activo</span>`}</td>
              ${gestiona
                ? html`<td class="acciones-fila">
                    <a class="boton boton-chico" href="#/reservas?idTurnoFijo=${t.idTurnoFijo}" data-semanas="${t.idTurnoFijo}">Ver semanas</a>
                    ${t.fechaBaja ? '' : html`<button class="boton boton-chico boton-texto" data-baja="${t.idTurnoFijo}">Dar de baja</button>`}</td>`
                : ''}
            </tr>`,
          )}</tbody></table></div>`
      : vacio('No hay turnos fijos.')}`);

  lugar.querySelector('[data-todos]').addEventListener('change', (e) => ir(e.target.checked ? '/turnos-fijos?todos=1' : '/turnos-fijos'));
  lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
    if (await nuevoTurno(espacios)) ir('/turnos-fijos');
  });
  lugar.querySelectorAll('[data-semanas]').forEach((a) =>
    a.addEventListener('click', (e) => {
      e.preventDefault();
      ir(`/reservas?idTurnoFijo=${a.dataset.semanas}&desde=&hasta=`);
    }),
  );
  lugar.querySelectorAll('[data-baja]').forEach((b) =>
    b.addEventListener('click', async () => {
      const t = lista.find((x) => String(x.idTurnoFijo) === b.dataset.baja);
      const si = await confirmar({
        titulo: 'Dar de baja el turno fijo',
        texto: `${t.cliente} deja de venir los ${t.diaSemana} a las ${t.horaInicio}. Se cancelan las semanas que vienen, salvo las que ya pagaron (RN22).`,
        boton: 'Dar de baja',
        peligro: true,
      });
      if (!si) return;
      try {
        await borrar(`/turnos-fijos/${t.idTurnoFijo}`);
        avisar('Turno fijo dado de baja.');
        ir('/turnos-fijos');
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
}
