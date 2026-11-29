// Navegación entre pantallas y el logo, separados de main.js para que las pantallas
// puedan usarlos sin importar main.js.

import { crudo } from './html.js';

/** Lleva a otra pantalla. Si ya está en esa dirección, la vuelve a dibujar. */
export function ir(ruta) {
  if (location.hash === `#${ruta}`) window.dispatchEvent(new HashChangeEvent('hashchange'));
  else location.hash = ruta;
}

// Dibujo de una cancha vista desde arriba: el logo del sistema.
export const logoCancha = crudo(`<svg class="logo" viewBox="0 0 48 32" aria-hidden="true">
  <rect x="1.5" y="1.5" width="45" height="29" rx="2" fill="none" stroke="currentColor" stroke-width="2"/>
  <line x1="24" y1="1.5" x2="24" y2="30.5" stroke="currentColor" stroke-width="2"/>
  <circle cx="24" cy="16" r="5" fill="none" stroke="var(--marca)" stroke-width="2"/>
  <rect x="1.5" y="9" width="6" height="14" fill="none" stroke="currentColor" stroke-width="2"/>
  <rect x="40.5" y="9" width="6" height="14" fill="none" stroke="currentColor" stroke-width="2"/>
</svg>`);

/** Encabezado de cada pantalla: título, una línea de ayuda y los botones de la derecha. */
export { cabecera } from './cabecera.js';
