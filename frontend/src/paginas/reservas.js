// Lista de reservas con filtros (RF09): por fechas, estado y espacio.

import { consulta, get } from '../api.js';
import { espaciosConTipo, ordenarEspacios } from '../componentes.js';
import { fechaApi, isoDia, leerFecha, plata, rango, sumarDias } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { cargando, estado, leerFormulario, opciones, vacio } from '../ui.js';

const estados = [
  { valor: 'Pendiente', texto: 'Pendientes de seña' },
  { valor: 'Confirmada', texto: 'Confirmadas' },
  { valor: 'Cancelada', texto: 'Canceladas' },
  { valor: 'Vencida', texto: 'Vencidas' },
];

export default async function reservas(lugar, { consulta: parametros }) {
  lugar.innerHTML = String(cargando());
  const hoy = new Date();
  const filtro = {
    desde: parametros.get('desde') ?? isoDia(hoy),
    hasta: parametros.get('hasta') ?? isoDia(sumarDias(hoy, 60)),
    estado: parametros.get('estado') ?? '',
    idEspacio: parametros.get('idEspacio') ?? '',
    idTurnoFijo: parametros.get('idTurnoFijo') ?? '', // las semanas de un turno fijo
  };

  const hasta = filtro.hasta ? fechaApi(sumarDias(leerFecha(filtro.hasta), 1)) : '';
  const [lista, espacios] = await Promise.all([
    get(`/reservas${consulta({ desde: filtro.desde ? `${filtro.desde}T00:00:00` : '', hasta, estado: filtro.estado, idEspacio: filtro.idEspacio, idTurnoFijo: filtro.idTurnoFijo })}`),
    get('/espacios'),
  ]);
  lista.sort((a, b) => leerFecha(a.fechaHoraInicio) - leerFecha(b.fechaHoraInicio));

  lugar.innerHTML = String(html`
    ${cabecera(
      'Reservas',
      'Las reservas de los espacios y las canchas. Tocá una para ver sus pagos, modificarla o cancelarla.',
      puede(PERMISOS.reservas) ? html`<a class="boton boton-principal" href="#/reservas/nueva">Nueva reserva</a>` : '',
    )}
    <form class="filtros" data-filtros>
      <label class="campo"><span>Desde</span><input type="date" name="desde" value="${filtro.desde}" /></label>
      <label class="campo"><span>Hasta</span><input type="date" name="hasta" value="${filtro.hasta}" /></label>
      <label class="campo"><span>Estado</span>
        <select name="estado">${opciones(estados, (e) => e.valor, (e) => e.texto, filtro.estado, 'Todos')}</select></label>
      <label class="campo"><span>Espacio</span>
        <select name="idEspacio">${opciones(ordenarEspacios(espacios), (e) => e.idEspacio, (e) => e.nombre, filtro.idEspacio, 'Todos')}</select></label>
      ${filtro.idTurnoFijo ? html`<input type="hidden" name="idTurnoFijo" value="${filtro.idTurnoFijo}" />
        <span class="etiqueta">Semanas del turno fijo ${filtro.idTurnoFijo}</span>` : ''}
      <button class="boton" type="submit">Filtrar</button>
    </form>
    ${lista.length
      ? html`<div class="tabla-envoltorio"><table>
          <thead><tr><th>N.º</th><th>Fecha y horario</th><th>Cliente</th><th>Espacios</th><th>Estado</th><th class="numero">Total</th></tr></thead>
          <tbody>${lista.map(
            (r) => html`<tr class="clic" data-id="${r.idReserva}" tabindex="0">
              <td class="secundario">${r.idReserva}</td>
              <td>${rango(r.fechaHoraInicio, r.fechaHoraFin)}</td>
              <td><strong>${r.cliente}</strong>${r.idTurnoFijo ? html` <span class="etiqueta">fijo</span>` : ''}</td>
              <td>${espaciosConTipo(r.espacios, espacios)}</td>
              <td>${estado(r.estado)}</td>
              <td class="numero">${plata(r.montoTotal)}</td>
            </tr>`,
          )}</tbody></table></div>
          <p class="nota" style="margin-top:.6rem">${lista.length === 1 ? '1 reserva' : `${lista.length} reservas`}.</p>`
      : vacio('No hay reservas con estos filtros.')}`);

  lugar.querySelector('[data-filtros]').addEventListener('submit', (e) => {
    e.preventDefault();
    const v = leerFormulario(e.target);
    ir(`/reservas${consulta(v)}`);
  });
  lugar.querySelectorAll('tr[data-id]').forEach((fila) => {
    const abrir = () => ir(`/reservas/${fila.dataset.id}`);
    fila.addEventListener('click', abrir);
    fila.addEventListener('keydown', (e) => {
      if (e.key === 'Enter') abrir();
    });
  });
}
