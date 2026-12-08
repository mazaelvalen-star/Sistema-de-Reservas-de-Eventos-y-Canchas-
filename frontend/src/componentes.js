// Piezas que se repiten entre pantallas: el buscador de clientes, el domicilio, el horario
// de una reserva y la etiqueta de cada espacio.

import { get } from './api.js';
import { aApi, isoDia, nombreTipo, sumarDias } from './formato.js';
import { crudo, html } from './html.js';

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

// ---------------------------------------------------------------- armado y decoración (cátedra, 01/12/2026)

// RN16 y RN28: el armado se elige de dos listas. SUPUESTO C20: hasta 50 mesas; RN28: hasta 12 sillas.
const numeros = (hasta) => Array.from({ length: hasta }, (_, i) => i + 1);
export const camposArmado = (r = {}) => html`<div class="filas">
    <label class="campo"><span>Mesas</span>
      <select name="cantidadMesas"><option value="">Sin indicar</option>${numeros(50).map(
        (n) => html`<option value="${n}" ${r.cantidadMesas === n ? crudo('selected') : ''}>${n}</option>`,
      )}</select></label>
    <label class="campo"><span>Sillas por mesa</span>
      <select name="sillasPorMesa"><option value="">Sin indicar</option>${numeros(12).map(
        (n) => html`<option value="${n}" ${r.sillasPorMesa === n ? crudo('selected') : ''}>${n}</option>`,
      )}</select>
      <small>Como mucho 12 por mesa (RN28).</small></label>
  </div>
  <p class="nota" data-lugares hidden></p>
  <label class="campo"><span>Otros pedidos del armado</span>
    <textarea name="detalleArmado" maxlength="500" data-validar="libre" placeholder="Mesa dulce, tablón para el pernil, escenario…">${r.detalleArmado ?? ''}</textarea></label>`;

/** Los campos de la decoración: un sí/no y, si es sí, desde cuándo (RN17). */
export const camposDecoracion = ({ lleva = false, fecha = '', hora = '' } = {}) => html`
  <label class="tilde"><input type="checkbox" name="llevaDecoracion" ${lleva ? crudo('checked') : ''} /> Ingresan antes a decorar</label>
  <div class="filas" data-decoracion ${lleva ? '' : crudo('hidden')}>
    <label class="campo"><span>Día de ingreso</span><input name="decoracionFecha" type="date" value="${fecha}" required
      data-requerido="Indicá el día en que ingresan a decorar." /></label>
    <label class="campo"><span>Hora de ingreso</span><input name="decoracionHora" type="time" step="1800" value="${hora}" required
      data-requerido="Indicá la hora en que ingresan a decorar." />
      <small>Antes del inicio del evento. Desde esa hora el espacio queda ocupado (RN17).</small></label>
  </div>`;

/**
 * Engancha la decoración (mostrar u ocultar la fecha y la hora) y el resumen del armado: cuántos
 * lugares sentados da y si alcanza para los invitados o supera la capacidad.
 */
export function engancharArmadoYDecoracion(form, capacidad = () => null) {
  const decoracion = form.querySelector('[data-decoracion]');
  form.elements.llevaDecoracion.addEventListener('change', () => {
    decoracion.hidden = !form.elements.llevaDecoracion.checked;
  });
  const resumen = form.querySelector('[data-lugares]');
  const actualizar = () => {
    const mesas = Number(form.elements.cantidadMesas.value || 0);
    const sillas = Number(form.elements.sillasPorMesa.value || 0);
    const invitados = Number(form.elements.cantidadInvitados?.value || 0);
    if (!mesas && !sillas) {
      resumen.hidden = true;
      return;
    }
    if (!mesas || !sillas) {
      resumen.textContent = 'Elegí las dos cosas: cuántas mesas y cuántas sillas lleva cada una.';
      resumen.hidden = false;
      return;
    }
    const lugares = mesas * sillas;
    const tope = capacidad();
    let texto = `${mesas} ${mesas === 1 ? 'mesa' : 'mesas'} de ${sillas} ${sillas === 1 ? 'silla' : 'sillas'}: ${lugares} lugares sentados.`;
    if (invitados && lugares < invitados) texto += ` Son menos que los ${invitados} invitados.`;
    if (tope && lugares > tope) texto += ` Ojo: los espacios elegidos tienen lugar para ${tope} personas.`;
    resumen.textContent = texto;
    resumen.hidden = false;
  };
  form.addEventListener('change', actualizar);
  form.addEventListener('input', actualizar);
  actualizar();
}

/** Los datos del armado y la decoración, como los espera la API. */
export const leerArmadoYDecoracion = (v) => ({
  cantidadMesas: v.cantidadMesas ? Number(v.cantidadMesas) : null,
  sillasPorMesa: v.sillasPorMesa ? Number(v.sillasPorMesa) : null,
  detalleArmado: v.detalleArmado || null,
  llevaDecoracion: Boolean(v.llevaDecoracion),
  ingresoDecoracion: v.llevaDecoracion && v.decoracionFecha && v.decoracionHora ? aApi(v.decoracionFecha, v.decoracionHora) : null,
});

// ---------------------------------------------------------------- domicilio

// Cada campo dice qué acepta (data-validar): ver validacion.js.
export const camposDomicilio = (d = {}) => html`<fieldset>
  <legend>Domicilio</legend>
  <div class="filas">
    <label class="campo"><span>Calle</span><input name="calle" value="${d.calle ?? ''}" required maxlength="80" data-validar="texto" /></label>
    <label class="campo"><span>Número</span><input name="numero" value="${d.numero ?? ''}" required data-validar="numeroPuerta" placeholder="S/N si no tiene" /></label>
    <label class="campo"><span>Piso y depto.</span><input name="pisoDepto" value="${d.pisoDepto ?? ''}" maxlength="20" data-validar="pisoDepto" /></label>
    <label class="campo"><span>Barrio</span><input name="barrio" value="${d.barrio ?? ''}" maxlength="60" data-validar="texto" /></label>
    <label class="campo"><span>Localidad</span><input name="localidad" value="${d.localidad ?? 'San Miguel de Tucumán'}" required maxlength="60" data-validar="texto" /></label>
    <label class="campo"><span>Código postal</span><input name="codigoPostal" value="${d.codigoPostal ?? ''}" data-validar="codigoPostal" placeholder="4000" /></label>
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
 * Solo ofrece los clientes activos: a uno dado de baja no se le registran reservas (RN11).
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
        const encontrados = await get(`/clientes?activos=true&buscar=${encodeURIComponent(texto)}`);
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
