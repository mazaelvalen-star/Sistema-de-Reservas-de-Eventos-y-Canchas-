// Piezas que usan todas las pantallas: avisos, ventanas, errores y formularios.
//
// Los tres mensajes que pidió la cátedra (01/12/2026):
//   · qué dato está mal, al lado de cada campo (validacion.js y mostrarErrorEnFormulario);
//   · una pregunta antes de lo importante (confirmar y confirmarConMotivo);
//   · un aviso cuando algo salió bien (avisar).

import { html } from './html.js';
import { formularioValido, marcarErroresDeLaApi, validarEnVivo } from './validacion.js';

// ---------------------------------------------------------------- avisos cortos

export function avisar(texto, tipo = 'ok') {
  let zona = document.querySelector('.avisos');
  if (!zona) {
    zona = document.createElement('div');
    zona.className = 'avisos';
    zona.setAttribute('role', 'status');
    zona.setAttribute('aria-live', 'polite');
    document.body.append(zona);
  }
  const aviso = document.createElement('div');
  aviso.className = `aviso aviso-${tipo}`;
  aviso.textContent = texto;
  zona.append(aviso);
  setTimeout(() => aviso.remove(), 4500);
}

// ---------------------------------------------------------------- errores de la API

/** Un recuadro con el mensaje de la API y, si los hay, los errores de cada campo. */
export function cajaDeError(error) {
  if (!error) return '';
  const campos = error.campos ? Object.values(error.campos).flat() : [];
  const esReglaDeNegocio = /^RN\d+$/.test(error.regla ?? '');
  return html`<div class="error" role="alert">
    <p>${error.message}</p>
    ${campos.length ? html`<ul>${campos.map((c) => html`<li>${c}</li>`)}</ul>` : ''}
    ${esReglaDeNegocio ? html`<p class="regla">Regla de negocio ${error.regla}</p>` : ''}
  </div>`;
}

export function mostrarError(lugar, error) {
  if (!lugar) return;
  lugar.innerHTML = String(cajaDeError(error));
  lugar.hidden = false;
  lugar.scrollIntoView?.({ block: 'nearest' });
}

/**
 * El error de la API en un formulario: los datos mal cargados van al lado de cada campo (si la API
 * dice cuáles son), y en el recuadro de errores queda el resumen, con los que no tienen un campo
 * a la vista.
 */
export function mostrarErrorEnFormulario(form, lugar, error) {
  const sinCampo = marcarErroresDeLaApi(form, error);
  if (sinCampo === null) return mostrarError(lugar, error);
  // ErrorApi es un Error: su mensaje no se copia con {...error}, por eso va aparte.
  mostrarError(lugar, { ...error, message: error.message, campos: Object.keys(sinCampo).length ? sinCampo : null });
}

export function limpiarError(lugar) {
  if (!lugar) return;
  lugar.innerHTML = '';
  lugar.hidden = true;
}

// ---------------------------------------------------------------- ventanas

/**
 * Abre una ventana con <dialog> (Esc la cierra). `alAbrir(ventana, cerrar)` engancha los eventos.
 * Devuelve una promesa que se resuelve con lo que se pase a cerrar(valor).
 */
export function abrirVentana({ titulo, contenido, ancho = 'normal', alAbrir }) {
  return new Promise((resolver) => {
    const dialogo = document.createElement('dialog');
    dialogo.className = `ventana ventana-${ancho}`;
    dialogo.innerHTML = String(html`<div class="ventana-cabecera">
        <h2>${titulo}</h2>
        <button type="button" class="boton-icono" data-cerrar aria-label="Cerrar">✕</button>
      </div>
      <div class="ventana-cuerpo">${contenido}</div>`);
    document.body.append(dialogo);

    let resultado;
    const cerrar = (valor) => {
      resultado = valor;
      dialogo.close();
    };
    dialogo.addEventListener('close', () => {
      dialogo.remove();
      resolver(resultado);
    });
    dialogo.querySelector('[data-cerrar]').addEventListener('click', () => cerrar());
    dialogo.querySelectorAll('[data-cancelar]').forEach((b) => b.addEventListener('click', () => cerrar()));
    dialogo.showModal();
    alAbrir?.(dialogo, cerrar);
    dialogo.querySelector('input:not([type=hidden]), select, textarea')?.focus();
  });
}

/** Pregunta antes de algo que no se puede deshacer. Devuelve true si confirma. */
export function confirmar({ titulo, texto, boton = 'Confirmar', peligro = false }) {
  return abrirVentana({
    titulo,
    ancho: 'chica',
    contenido: html`<p class="confirmacion">${texto}</p>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="button" class="boton ${peligro ? 'boton-peligro' : 'boton-principal'}" data-si>${boton}</button>
      </div>`,
    alAbrir: (v, cerrar) => v.querySelector('[data-si]').addEventListener('click', () => cerrar(true)),
  }).then(Boolean);
}

/**
 * Como confirmar, pero además pide un motivo (opcional u obligatorio), que queda en el historial
 * de cambios (RN31). Devuelve { motivo } si confirma, o null.
 */
export function confirmarConMotivo({ titulo, texto, boton = 'Confirmar', peligro = false, obligatorio = false, ayuda = '' }) {
  return abrirVentana({
    titulo,
    contenido: html`<form class="formulario" novalidate>
      ${texto ? html`<p class="confirmacion">${texto}</p>` : ''}
      <label class="campo"><span>Motivo${obligatorio ? '' : ' (opcional)'}</span>
        <textarea name="motivo" maxlength="200" rows="2" data-validar="libre" data-requerido="Escribí el motivo." ${obligatorio ? 'required' : ''}></textarea>
        <small>${ayuda || 'Queda en el historial de cambios, junto con tu usuario y la fecha.'}</small></label>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton ${peligro ? 'boton-peligro' : 'boton-principal'}">${boton}</button>
      </div>
    </form>`,
    alAbrir: (v, cerrar) => {
      // El motivo se revisa como cualquier texto libre: sin < ni >, y obligatorio si lo piden.
      const form = validarEnVivo(v.querySelector('form'));
      form.addEventListener('submit', (e) => {
        e.preventDefault();
        if (!formularioValido(form)) return;
        cerrar({ motivo: form.elements.motivo.value.trim() || null });
      });
    },
  }).then((r) => r ?? null);
}

// ---------------------------------------------------------------- formularios

/** Los valores de un <form>: los checkbox como true/false, los demás como texto recortado. */
export function leerFormulario(form) {
  const valores = {};
  for (const campo of form.elements) {
    if (!campo.name || campo.disabled) continue;
    if (campo.type === 'checkbox') valores[campo.name] = campo.checked;
    else if (campo.type === 'radio') {
      if (campo.checked) valores[campo.name] = campo.value;
    } else valores[campo.name] = campo.value.trim();
  }
  return valores;
}

/** Desactiva el botón mientras se espera a la API, para que no se mande dos veces. */
export async function mientrasEspera(boton, tarea) {
  const textoOriginal = boton?.textContent;
  if (boton) {
    boton.disabled = true;
    boton.dataset.esperando = 'true';
  }
  try {
    return await tarea();
  } finally {
    if (boton) {
      boton.disabled = false;
      delete boton.dataset.esperando;
      boton.textContent = textoOriginal;
    }
  }
}

/** Un texto vacío pasa a null, para los campos opcionales de la API. */
export const oNull = (texto) => (texto === undefined || texto === '' ? null : texto);

// ---------------------------------------------------------------- piezas chicas

const nombresEstado = { Pendiente: 'Pendiente de seña', Confirmada: 'Confirmada', Cancelada: 'Cancelada', Vencida: 'Vencida' };

export const estado = (valor) => html`<span class="estado estado-${String(valor).toLowerCase()}">${nombresEstado[valor] ?? valor}</span>`;

export const vacio = (texto, accion = '') => html`<div class="vacio"><p>${texto}</p>${accion}</div>`;

export const cargando = () => html`<div class="cargando" aria-busy="true">Cargando…</div>`;

export function opciones(lista, valorDe, textoDe, elegido, primera = null) {
  return html`${primera !== null ? html`<option value="">${primera}</option>` : ''}${lista.map(
    (item) => html`<option value="${valorDe(item)}" ${String(valorDe(item)) === String(elegido ?? '') ? 'selected' : ''}>${textoDe(item)}</option>`,
  )}`;
}
