// Nueva reserva (RF05): cliente, horario y espacios. Mientras se completa, muestra qué espacios
// están libres en ese horario (RN01) y cuánto saldría según la condición del cliente (RN07).
// El precio y la seña definitivos los calcula la API al guardar.
// Las actividades del gremio se anotan como evento oficial: sin cliente y sin cargo (RN24). Como no
// se cobran, solo las puede anotar un perfil con el permiso EVENTOS_OFICIALES (RN33).
// Correcciones de la cátedra (01/12/2026): el armado se elige de listas (mesas y sillas por mesa,
// hasta 12: RN28) y la decoración es un sí/no; los números no aceptan letras.

import { get, post } from '../api.js';
import {
  buscadorDeClientes,
  camposArmado,
  camposDecoracion,
  camposHorario,
  claseTipo,
  condicionDe,
  engancharArmadoYDecoracion,
  leerArmadoYDecoracion,
  leerHorario,
  nombreCliente,
  ordenarEspacios,
} from '../componentes.js';
import { horasEntre, isoDia, nombreCondicion, nombreTipo, plata, rango } from '../formato.js';
import { crudo, html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { avisar, cargando, confirmar, leerFormulario, limpiarError, mientrasEspera, mostrarError, mostrarErrorEnFormulario } from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';
import { editarCliente } from './clientes.js';

// RN15 (29/11/2026): la seña mínima depende del espacio; cada uno trae la suya (seniaMinima). Si
// la reserva junta varios, se suman (C19). Acá es solo el cálculo previo: la que vale es la que
// devuelve la API al guardar.
const seniaMinimaDe = (elegidos, total) =>
  Math.min(total, elegidos.filter((e) => e.tipo !== 'Cancha').reduce((suma, e) => suma + Number(e.seniaMinima ?? 0), 0));

const tiposDeEvento = ['Cumpleaños', 'Cumpleaños de 15', 'Casamiento', 'Bautismo', 'Reunión familiar'];

export default async function reservaNueva(lugar, { consulta }) {
  lugar.innerHTML = String(cargando());
  const [espaciosTodos, tarifas, clienteInicial] = await Promise.all([
    get('/espacios?soloHabilitados=true'),
    get('/tarifas'),
    consulta.get('cliente') ? get(`/clientes/${consulta.get('cliente')}`) : null,
  ]);
  const espacios = ordenarEspacios(espaciosTodos);

  const espacioInicial = espacios.find((e) => String(e.idEspacio) === consulta.get('espacio'));
  const esCancha = espacioInicial?.tipo === 'Cancha';
  const estado = {
    cliente: clienteInicial,
    seleccion: new Set(espacioInicial ? [espacioInicial.idEspacio] : []),
    horario: null,
    libres: null, // Set de idEspacio libres en el horario elegido, o null si todavía no se sabe
  };

  lugar.innerHTML = String(html`
    ${cabecera('Nueva reserva', 'Elegí el cliente, el horario y los espacios. El precio sale de la tarifa de afiliado o de no afiliado.')}
    <form class="columnas" novalidate>
      <div class="pila">
        <section class="panel">
          <h2>Cliente</h2>
          ${puede(PERMISOS.eventosOficiales)
            ? html`<label class="tilde" style="margin-bottom:.75rem"><input type="checkbox" name="eventoOficial" /> Evento oficial del gremio</label>`
            : ''}
          <div data-cliente></div>
          <p class="nota" data-nota-oficial hidden>Las actividades del gremio se anotan como evento oficial: no van a nombre de
            un cliente, no se cobran y quedan confirmadas (RN24). Escribí el nombre de la actividad en «Datos del evento».</p>
        </section>
        <section class="panel">
          <h2>Cuándo</h2>
          ${camposHorario({
            fecha: consulta.get('fecha') ?? isoDia(new Date()),
            desde: consulta.get('desde') ?? (espacioInicial ? (esCancha ? '20:00' : '21:00') : ''),
            hasta: consulta.get('hasta') ?? (espacioInicial ? (esCancha ? '21:00' : '04:00') : ''),
          })}
          <p class="nota" data-aviso-canchas hidden>Las canchas se reservan por horas enteras: por ejemplo, de 20:00 a 22:00 (RN23).</p>
        </section>
        <section class="panel">
          <div class="panel-titulo"><h2>Espacios</h2><span class="secundario" data-estado-disponibilidad></span></div>
          <ul class="lista-espacios" data-espacios></ul>
        </section>
        <section class="panel" data-evento hidden>
          <h2>Datos del evento</h2>
          <div class="formulario">
            <div class="filas">
              <label class="campo"><span data-titulo-tipo>Tipo de evento</span>
                <input name="tipoEvento" list="tipos-evento" maxlength="60" data-validar="texto" placeholder="Cumpleaños, casamiento…" />
                <datalist id="tipos-evento">${tiposDeEvento.map((t) => html`<option value="${t}"></option>`)}</datalist></label>
              <label class="campo"><span>Invitados</span>
                <input name="cantidadInvitados" data-validar="entero" data-min="1" data-max="5000" placeholder="Solo números" /></label>
            </div>
            <h3 class="subtitulo">Armado</h3>
            ${camposArmado()}
            <h3 class="subtitulo">Decoración</h3>
            ${camposDecoracion()}
          </div>
        </section>
      </div>

      <aside class="panel presupuesto">
        <h2>Precio estimado</h2>
        <div data-presupuesto></div>
        <div data-error hidden></div>
        <div class="acciones">
          <a class="boton" href="#/reservas">Volver</a>
          <button type="submit" class="boton boton-principal">Registrar la reserva</button>
        </div>
      </aside>
    </form>`);

  const form = validarEnVivo(lugar.querySelector('form'));
  const cajaError = form.querySelector('[data-error]');
  const oficial = () => Boolean(form.elements.eventoOficial?.checked);
  engancharArmadoYDecoracion(form, () =>
    espacios.filter((e) => estado.seleccion.has(e.idEspacio)).reduce((suma, e) => suma + e.capacidad, 0) || null);

  buscadorDeClientes(form.querySelector('[data-cliente]'), {
    inicial: estado.cliente,
    alElegir: (cliente) => {
      estado.cliente = cliente;
      dibujarPresupuesto();
    },
    alCrear: () => editarCliente(),
  });

  // ------------------------------------------------------------ espacios y disponibilidad
  const dibujarEspacios = () => {
    const lista = form.querySelector('[data-espacios]');
    lista.innerHTML = String(html`${espacios.map((e) => {
      const libre = estado.libres ? estado.libres.has(e.idEspacio) : null;
      return html`<li><label class="opcion-espacio ${claseTipo(e.tipo)} ${libre === false ? 'ocupado' : ''}">
        <input type="checkbox" value="${e.idEspacio}" ${estado.seleccion.has(e.idEspacio) ? crudo('checked') : ''} />
        <span><strong>${e.nombre}</strong><br /><span class="secundario">${nombreTipo[e.tipo]}, hasta ${e.capacidad} personas</span></span>
        ${libre === null ? '' : libre ? html`<span class="libre">Libre</span>` : html`<span class="no-libre">Ocupado</span>`}
      </label></li>`;
    })}`);
    lista.querySelectorAll('input').forEach((check) =>
      check.addEventListener('change', () => {
        const id = Number(check.value);
        if (check.checked) estado.seleccion.add(id);
        else estado.seleccion.delete(id);
        actualizarEvento();
        dibujarPresupuesto();
      }),
    );
  };

  let consultaEnCurso = 0;
  const consultarDisponibilidad = async () => {
    estado.horario = leerHorario(form);
    const aviso = form.querySelector('[data-estado-disponibilidad]');
    const numero = ++consultaEnCurso;
    if (!estado.horario || horasEntre(estado.horario.inicio, estado.horario.fin) <= 0) {
      estado.libres = null;
      aviso.textContent = 'Completá el horario para ver qué está libre.';
      dibujarEspacios();
      dibujarPresupuesto();
      return;
    }
    aviso.textContent = 'Buscando…';
    try {
      const libres = await get(`/espacios/disponibles?inicio=${estado.horario.inicio}&fin=${estado.horario.fin}`);
      if (numero !== consultaEnCurso) return; // llegó tarde: ya se cambió el horario
      estado.libres = new Set(libres.map((e) => e.idEspacio));
      aviso.textContent = `Libres ${rango(estado.horario.inicio, estado.horario.fin)}`;
    } catch (err) {
      estado.libres = null;
      aviso.textContent = err.message;
    }
    dibujarEspacios();
    dibujarPresupuesto();
  };

  // ------------------------------------------------------------ presupuesto
  const dibujarPresupuesto = () => {
    const lugarPresupuesto = form.querySelector('[data-presupuesto]');
    const elegidos = espacios.filter((e) => estado.seleccion.has(e.idEspacio));
    const horas = estado.horario ? horasEntre(estado.horario.inicio, estado.horario.fin) : null;
    const hayCanchas = elegidos.some((e) => e.tipo === 'Cancha');
    form.querySelector('[data-aviso-canchas]').hidden = !(hayCanchas && horas !== null && !Number.isInteger(horas));

    if (oficial()) {
      // RN24: un evento oficial no tiene cliente, así que no hay tarifa que mirar.
      lugarPresupuesto.innerHTML = String(elegidos.length
        ? html`<p class="secundario">Evento oficial del gremio.</p>
            ${elegidos.map((e) => html`<div class="linea"><span>${e.nombre}</span><span>${plata(0)}</span></div>`)}
            <div class="linea total"><span>Total</span><span>${plata(0)}</span></div>
            <p class="nota">No se cobra: queda confirmado al registrarlo, sin seña (RN24).</p>`
        : html`<p class="secundario">Elegí al menos un espacio.</p>`);
      return;
    }
    if (!estado.cliente) {
      lugarPresupuesto.innerHTML = String(html`<p class="secundario">Elegí el cliente: el precio depende de si es afiliado o no.</p>`);
      return;
    }
    if (!elegidos.length) {
      lugarPresupuesto.innerHTML = String(html`<p class="secundario">Elegí al menos un espacio.</p>`);
      return;
    }
    const condicion = condicionDe(estado.cliente);
    let total = 0;
    let faltaTarifa = false;
    const lineas = elegidos.map((e) => {
      const tarifa = tarifas.find((t) => t.idEspacio === e.idEspacio && t.condicion === condicion);
      if (!tarifa) {
        faltaTarifa = true;
        return html`<div class="linea"><span>${e.nombre}</span><span class="no-libre">Sin tarifa</span></div>`;
      }
      const porHora = e.tipo === 'Cancha';
      const monto = porHora ? tarifa.monto * (horas ?? 0) : tarifa.monto;
      total += monto;
      return html`<div class="linea"><span>${e.nombre}${porHora ? html`<br /><span class="secundario">${plata(tarifa.monto)} por hora${horas ? `, ${horas} h` : ''}</span>` : ''}</span><span>${plata(monto)}</span></div>`;
    });
    const llevaSenia = elegidos.some((e) => e.tipo !== 'Cancha');
    const senia = llevaSenia ? seniaMinimaDe(elegidos, total) : 0;
    lugarPresupuesto.innerHTML = String(html`
      <p class="secundario">${nombreCliente(estado.cliente)}: tarifa de ${nombreCondicion[condicion].toLowerCase()}.</p>
      ${lineas}
      <div class="linea total"><span>Total</span><span>${plata(total)}</span></div>
      ${faltaTarifa ? html`<p class="nota no-libre">Un espacio sin tarifa para esta condición no se puede reservar (RN07).</p>` : ''}
      <p class="nota">${llevaSenia
        ? `Para confirmarla hace falta una seña de al menos ${plata(senia)}${elegidos.filter((e) => e.tipo !== 'Cancha').length > 1 ? ', la suma de la de cada espacio' : ''} (RN15). Hasta entonces no guarda el lugar (RN06).`
        : 'Solo canchas: queda confirmada al registrarla y se paga cuando juegan (RN20).'}</p>`);
  };

  // Los datos del evento aparecen si hay algún espacio que no es cancha, o si es un evento oficial,
  // que siempre lleva el nombre de la actividad (RN24).
  const actualizarEvento = () => {
    const esOficial = oficial();
    const hayEvento = esOficial || espacios.some((e) => estado.seleccion.has(e.idEspacio) && e.tipo !== 'Cancha');
    form.querySelector('[data-evento]').hidden = !hayEvento;
    form.querySelector('[data-titulo-tipo]').textContent = esOficial ? 'Nombre de la actividad' : 'Tipo de evento';
    form.elements.tipoEvento.placeholder = esOficial ? 'Asamblea de delegados, torneo…' : 'Cumpleaños, casamiento…';
    form.elements.tipoEvento.required = esOficial;
  };

  let espera;
  form.querySelectorAll('input[name=fecha], input[name=desde], input[name=hasta]').forEach((campo) =>
    campo.addEventListener('input', () => {
      clearTimeout(espera);
      espera = setTimeout(consultarDisponibilidad, 250);
    }),
  );
  form.elements.eventoOficial?.addEventListener('change', () => {
    const esOficial = oficial();
    form.querySelector('[data-cliente]').hidden = esOficial;
    form.querySelector('[data-nota-oficial]').hidden = !esOficial;
    actualizarEvento();
    dibujarPresupuesto();
  });

  // ------------------------------------------------------------ guardar
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    limpiarError(cajaError);
    const horario = leerHorario(form);
    const esOficial = oficial();
    if (!esOficial && !estado.cliente) return mostrarError(cajaError, { message: 'Elegí el cliente.' });
    if (!horario) return mostrarError(cajaError, { message: 'Completá la fecha y el horario.' });
    if (!estado.seleccion.size) return mostrarError(cajaError, { message: 'Elegí al menos un espacio.' });
    if (!formularioValido(form)) return mostrarError(cajaError, { message: 'Revisá los datos marcados en rojo.' });

    const v = leerFormulario(form);
    const hayEvento = !form.querySelector('[data-evento]').hidden;
    const armado = hayEvento ? leerArmadoYDecoracion(v) : leerArmadoYDecoracion({});
    if ((armado.cantidadMesas === null) !== (armado.sillasPorMesa === null))
      return mostrarError(cajaError, { message: 'En el armado, elegí las dos cosas: cuántas mesas y cuántas sillas por mesa (RN28).' });
    const cuerpo = {
      idCliente: esOficial ? null : estado.cliente.idCliente,
      idsEspacios: [...estado.seleccion],
      fechaHoraInicio: horario.inicio,
      fechaHoraFin: horario.fin,
      eventoOficial: esOficial,
      tipoEvento: hayEvento && v.tipoEvento ? v.tipoEvento : null,
      cantidadInvitados: hayEvento && v.cantidadInvitados ? Number(v.cantidadInvitados) : null,
      ...armado,
    };
    // RN24 y RN33: un evento oficial no se cobra. Se pregunta antes, porque es plata que no entra.
    if (esOficial) {
      const si = await confirmar({
        titulo: 'Registrar un evento oficial',
        texto: `«${v.tipoEvento}» se registra como actividad del gremio: no se cobra y queda confirmada. Queda a tu nombre en el historial. ¿Seguís?`,
        boton: 'Registrar sin cargo',
      });
      if (!si) return;
    }
    try {
      const reserva = await mientrasEspera(form.querySelector('button[type=submit]'), () => post('/reservas', cuerpo));
      avisar(
        reserva.estado === 'Confirmada'
          ? `Reserva ${reserva.idReserva} registrada y confirmada.`
          : `Reserva ${reserva.idReserva} registrada. Falta la seña para confirmarla.`,
      );
      ir(`/reservas/${reserva.idReserva}`);
    } catch (err) {
      mostrarErrorEnFormulario(form, cajaError, err);
      if (err.regla === 'RN01' && err.datos) mostrarAlternativas(err.datos);
    }
  });

  // RN01: si el horario choca, la API dice con qué reservas y qué espacios del mismo tipo están libres.
  const mostrarAlternativas = ({ conflictos = [], alternativas = [] }) => {
    const caja = cajaError.querySelector('.error');
    const lineas = html`
      ${conflictos.length
        ? html`<ul>${conflictos.map(
            (c) => html`<li>${c.espacio}: reserva ${c.idReserva}, ${rango(c.fechaHoraInicio, c.fechaHoraFin)}</li>`,
          )}</ul>`
        : ''}
      <div class="alternativas">
        ${alternativas.length
          ? html`<p>Libres en ese horario:</p>
              <ul>${alternativas.map(
                (a) => html`<li><button type="button" class="boton boton-chico" data-alternativa="${a.idEspacio}">Usar ${a.nombre}</button></li>`,
              )}</ul>`
          : html`<p>No hay otro espacio del mismo tipo libre en ese horario. Probá con otro día u horario.</p>`}
      </div>`;
    const regla = caja.querySelector('.regla');
    if (regla) regla.insertAdjacentHTML('beforebegin', String(lineas));
    else caja.insertAdjacentHTML('beforeend', String(lineas));
    caja.querySelectorAll('[data-alternativa]').forEach((b) =>
      b.addEventListener('click', () => {
        const alternativa = espacios.find((x) => String(x.idEspacio) === b.dataset.alternativa);
        const ocupado = conflictos.find((c) => {
          const espacio = espacios.find((x) => x.idEspacio === c.idEspacio);
          return estado.seleccion.has(c.idEspacio) && espacio?.tipo === alternativa.tipo;
        });
        if (ocupado) estado.seleccion.delete(ocupado.idEspacio);
        estado.seleccion.add(alternativa.idEspacio);
        limpiarError(cajaError);
        dibujarEspacios();
        dibujarPresupuesto();
        avisar(`Cambiado por ${alternativa.nombre}. Revisá y registrá la reserva.`);
      }),
    );
  };

  dibujarEspacios();
  actualizarEvento();
  await consultarDisponibilidad();
}
