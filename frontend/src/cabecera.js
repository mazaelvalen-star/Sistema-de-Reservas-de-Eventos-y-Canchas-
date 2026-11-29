import { html } from './html.js';

export const cabecera = (titulo, ayuda = '', acciones = '') => html`<header class="cabecera">
  <div>
    <h1>${titulo}</h1>
    ${ayuda ? html`<p class="ayuda">${ayuda}</p>` : ''}
  </div>
  ${acciones ? html`<div class="cabecera-acciones">${acciones}</div>` : ''}
</header>`;
