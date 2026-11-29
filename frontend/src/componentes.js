// Piezas que se repiten entre pantallas: el buscador de clientes, el domicilio, el horario
// de una reserva y la etiqueta de cada espacio.

import { get } from './api.js';
import { aApi, isoDia, nombreTipo, sumarDias } from './formato.js';
import { html } from './html.js';

// ---------------------------------------------------------------- espacios

export const claseTipo = (tipo) => `tipo-${String(tipo).toLowerCase()}`;

export const etiquetaTipo = (tipo) => html`<span class="tipo ${claseTipo(tipo)}">${nombreTipo[tipo] ?? tipo}</span>`;

const ordenTipos = ['Salon', 'Quincho', 'Cantina', 'Cancha'];
export const ordenarEspacios = (lista) =>
  [...lista].sort((a, b) => ordenTipos.indexOf(a.tipo) - ordenTipos.indexOf(b.tipo) || a.idEspacio - b.idEspacio);

/** Los espacios de una reserva, cada uno con el color de su tipo. */
export function espaciosConTipo(nombres, espacios) {
  return html`${nombres.map((nombre, i) => {
    const espacio = espacios.find((e) => e.nombre === nombre);
    return html`${i > 0 ? ', ' : ''}<span class="tipo ${espacio ? claseTipo(espacio.tipo) : ''}">${nombre}</span>`;
  })}`;
}

// ---------------------------------------------------------------- horario

/**
 * Campos de fecha y horario. Si la hora de fin es menor o igual que la de inicio, la reserva
 * termina al día siguiente: así se carga un evento de 21:00 a 04:00.
 */
export function camposHorario({ fecha = '', desde = '', hasta = '', paso = 1800, prefijo = '' } = {}) {
  return html`<div class="filas">
    <label class="campo"><span>Fecha</span>
      <input type="date" name="${prefijo}fecha" value="${fecha}" required /></label>
    <label class="campo"><span>Desde</span>
      <input type="time" name="${prefijo}desde" value="${desde}" step="${paso}" required /></label>
    <label class="campo"><span>Hasta</span>
      <input type="time" name="${prefijo}hasta" value="${hasta}" step="${paso}" required />
      <small data-dia-siguiente hidden>Termina al día siguiente.</small></label>
  </div>`;
}

/** Lee los campos de camposHorario y devuelve { inicio, fin } como los espera la API. */
export function leerHorario(form, prefijo = '') {
  const fecha = form.elements[`${prefijo}fecha`].value;
  const desde = form.elements[`${prefijo}desde`].value;
  const hasta = form.elements[`${prefijo}hasta`].value;
  const aviso = form.querySelector('[data-dia-siguiente]');
  if (!fecha || !desde || !hasta) {
    if (aviso) aviso.hidden = true;
    return null;
  }
  const otroDia = hasta <= desde;
  if (aviso) aviso.hidden = !otroDia;
  const diaFin = otroDia ? isoDia(sumarDias(new Date(`${fecha}T00:00`), 1)) : fecha;
  return { inicio: aApi(fecha, desde), fin: aApi(diaFin, hasta) };
}

// ---------------------------------------------------------------- domicilio

export const camposDomicilio = (d = {}) => html`<fieldset>
  <legend>Domicilio</legend>
  <div class="filas">
    <label class="campo"><span>Calle</span><input name="calle" value="${d.calle ?? ''}" required maxlength="80" /></label>
    <label class="campo"><span>Número</span><input name="numero" value="${d.numero ?? ''}" required maxlength="10" placeholder="S/N si no tiene" /></label>
    <label class="campo"><span>Piso y depto.</span><input name="pisoDepto" value="${d.pisoDepto ?? ''}" maxlength="20" /></label>
    <label class="campo"><span>Barrio</span><input name="barrio" value="${d.barrio ?? ''}" maxlength="60" /></label>
    <label class="campo"><span>Localidad</span><input name="localidad" value="${d.localidad ?? 'San Miguel de Tucumán'}" required maxlength="60" /></label>
    <label class="campo"><span>Código postal</span><input name="codigoPostal" value="${d.codigoPostal ?? ''}" maxlength="10" /></label>
  </div>
</fieldset>`;

export const leerDomicilio = (v) => ({
  calle: v.calle,
  numero: v.numero,
  pisoDepto: v.pisoDepto || null,
  barrio: v.barrio || null,
  localidad: v.localidad,
  codigoPostal: v.codigoPostal || null,
});

// ---------------------------------------------------------------- clientes

export const nombreCliente = (c) => `${c.apellido}, ${c.nombre}`;

export const condicionDe = (c) => (c.esAfiliado ? 'Afiliado' : 'NoAfiliado');

/**
 * Buscador de clientes por nombre, apellido o DNI. Llama a alElegir(cliente) cuando se elige uno.
 * `alCrear` abre el formulario de cliente nuevo y devuelve el cliente creado.
 */
export function buscadorDeClientes(lugar, { alElegir, alCrear, inicial = null }) {
  let elegido = inicial;

  const dibujar = () => {
    if (elegido) {
      lugar.innerHTML = String(html`<div class="cliente-elegido">
        <div>
          <strong>${nombreCliente(elegido)}</strong>
          <div class="secundario">DNI ${elegido.dni}, ${elegido.esAfiliado ? `afiliado ${elegido.nroAfiliado ?? ''}`.trim() : 'no afiliado'}</div>
        </div>
        <button type="button" class="boton boton-chico" data-cambiar>Cambiar</button>
      </div>`);
      lugar.querySelector('[data-cambiar]').addEventListener('click', () => {
        elegido = null;
        alElegir(null);
        dibujar();
        lugar.querySelector('input')?.focus();
      });
      return;
    }
    lugar.innerHTML = String(html`<div class="filtros" style="margin:0">
      <div class="campo buscador buscador-cliente">
        <input type="search" placeholder="Apellido, nombre o DNI" aria-label="Buscar cliente" autocomplete="off" />
        <ul class="sugerencias" hidden></ul>
      </div>
      ${alCrear ? html`<button type="button" class="boton" data-nuevo>Cliente nuevo</button>` : ''}
    </div>`);
    const entrada = lugar.querySelector('input');
    const lista = lugar.querySelector('.sugerencias');
    let espera;
    entrada.addEventListener('input', () => {
      clearTimeout(espera);
      const texto = entrada.value.trim();
      if (texto.length < 2) {
        lista.hidden = true;
        return;
      }
      espera = setTimeout(async () => {
        const encontrados = await get(`/clientes?buscar=${encodeURIComponent(texto)}`);
        lista.innerHTML = String(
          encontrados.length
            ? html`${encontrados.slice(0, 8).map(
                (c) => html`<li><button type="button" data-id="${c.idCliente}"><strong>${nombreCliente(c)}</strong>
                  <span class="secundario">DNI ${c.dni}, ${c.esAfiliado ? 'afiliado' : 'no afiliado'}</span></button></li>`,
              )}`
            : html`<li class="secundario" style="padding:.45rem .6rem">No hay clientes con «${texto}».</li>`,
        );
        lista.hidden = false;
        lista.querySelectorAll('button').forEach((b) =>
          b.addEventListener('click', () => {
            elegido = encontrados.find((c) => String(c.idCliente) === b.dataset.id);
            alElegir(elegido);
            dibujar();
          }),
        );
      }, 220);
    });
    entrada.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') lista.hidden = true;
    });
    lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
      const nuevo = await alCrear();
      if (nuevo) {
        elegido = nuevo;
        alElegir(nuevo);
        dibujar();
      }
    });
  };

  dibujar();
  return { elegido: () => elegido };
}
