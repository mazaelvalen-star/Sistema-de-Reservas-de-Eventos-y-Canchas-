// Inicio de sesión (RN25): usuario y clave. La API devuelve el token y el usuario con sus permisos.

import { post } from '../api.js';
import { crudo, html } from '../html.js';
import { logoCancha } from '../navegacion.js';
import { guardarSesion } from '../sesion.js';
import { leerFormulario, mientrasEspera, mostrarError } from '../ui.js';

// Las líneas de una cancha de fútbol vistas desde arriba, de fondo.
const lineas = crudo(`<svg class="lineas" viewBox="0 0 600 800" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
  <g fill="none" stroke="#fff" stroke-width="3">
    <rect x="40" y="40" width="520" height="720"/>
    <line x1="40" y1="400" x2="560" y2="400"/>
    <circle cx="300" cy="400" r="80"/>
    <rect x="170" y="40" width="260" height="110"/>
    <rect x="230" y="40" width="140" height="45"/>
    <rect x="170" y="650" width="260" height="110"/>
    <rect x="230" y="715" width="140" height="45"/>
    <path d="M250 150 A60 60 0 0 0 350 150"/>
    <path d="M250 650 A60 60 0 0 1 350 650"/>
  </g>
  <circle cx="300" cy="400" r="5" fill="#f2c94c"/>
</svg>`);

export default async function login(lugar, { consulta, mensaje }) {
  lugar.innerHTML = String(html`<div class="login">
    <section class="login-cancha">
      ${lineas}
      <div class="titulo">
        <h1>Reservas del Complejo ATEP</h1>
        <p>Salón, quinchos, cantina y canchas: qué está libre, quién reservó y cuánto falta cobrar.</p>
      </div>
      <p class="pie">Uso interno de la administración del complejo.</p>
    </section>
    <section class="login-formulario">
      <form novalidate>
        <div style="color:var(--cancha);margin-bottom:1.25rem">${logoCancha}</div>
        <h2>Iniciar sesión</h2>
        <p class="secundario">Entrá con tu usuario y tu clave.</p>
        <div class="formulario">
          <div data-error ${mensaje ? '' : crudo('hidden')}>${mensaje ? html`<div class="error" role="alert"><p>${mensaje}</p></div>` : ''}</div>
          <label class="campo"><span>Usuario</span>
            <input name="nombreUsuario" autocomplete="username" required autofocus /></label>
          <label class="campo"><span>Clave</span>
            <input name="clave" type="password" autocomplete="current-password" required /></label>
          <button class="boton boton-principal" type="submit">Entrar</button>
        </div>
        ${import.meta.env.DEV
          ? html`<div class="prueba">Usuarios de prueba: <code>admin</code> con la clave <code>Admin.2026</code>,
              o <code>administrativo</code> con <code>Atep.2026</code>.</div>`
          : ''}
      </form>
    </section>
  </div>`);

  const form = lugar.querySelector('form');
  const error = form.querySelector('[data-error]');
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const datos = leerFormulario(form);
    if (!datos.nombreUsuario || !datos.clave) {
      mostrarError(error, { message: 'Completá el usuario y la clave.' });
      return;
    }
    try {
      const sesion = await mientrasEspera(form.querySelector('button'), () => post('/auth/login', datos));
      guardarSesion(sesion);
      location.hash = consulta.get('volver') || '/';
    } catch (err) {
      mostrarError(error, err);
      form.elements.clave.select();
    }
  });
}
