// Inicio de sesión (RN25): usuario y clave. La API devuelve el token y el usuario con sus permisos.
// Después de 5 claves incorrectas seguidas, el usuario queda bloqueado 15 minutos (RN30); el
// mensaje lo manda la API. Si se olvidó la clave, «¿Te olvidaste la clave?» lleva a recuperarla
// (RN29), y si entra con una clave temporal, el sistema lo lleva a «Mi cuenta» para cambiarla.

import { post } from '../api.js';
import { crudo, html } from '../html.js';
import { logoCancha } from '../navegacion.js';
import { guardarSesion } from '../sesion.js';
import { leerFormulario, mientrasEspera, mostrarError } from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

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

/** La mitad de la cancha, que comparten el inicio de sesión y la recuperación de la clave. */
export const ladoDeLaCancha = () => html`<section class="login-cancha">
    ${lineas}
    <div class="titulo">
      <h1>Reservas del Complejo ATEP</h1>
      <p>Salón, quinchos, cantina y canchas: qué está libre, quién reservó y cuánto falta cobrar.</p>
    </div>
    <p class="pie">Uso interno de la administración del complejo.</p>
  </section>`;

export default async function login(lugar, { consulta, mensaje }) {
  const usuarioSugerido = consulta.get('usuario') ?? '';
  lugar.innerHTML = String(html`<div class="login">
    ${ladoDeLaCancha()}
    <section class="login-formulario">
      <form novalidate>
        <div style="color:var(--cancha);margin-bottom:1.25rem">${logoCancha}</div>
        <h2>Iniciar sesión</h2>
        <p class="secundario">Entrá con tu usuario y tu clave.</p>
        <div class="formulario">
          <div data-error ${mensaje ? '' : crudo('hidden')}>${mensaje ? html`<div class="error" role="alert"><p>${mensaje}</p></div>` : ''}</div>
          <label class="campo"><span>Usuario</span>
            <input name="nombreUsuario" autocomplete="username" required data-validar="usuario" maxlength="50"
              value="${usuarioSugerido}" data-requerido="Escribí tu usuario." /></label>
          <label class="campo"><span>Clave</span>
            <input name="clave" type="password" autocomplete="current-password" required data-requerido="Escribí tu clave." /></label>
          <button class="boton boton-principal" type="submit">Entrar</button>
          <a class="enlace-chico" href="#/recuperar" data-recuperar>¿Te olvidaste la clave?</a>
        </div>
        ${import.meta.env.DEV
          ? html`<div class="prueba">Usuarios de prueba: <code>admin</code> con la clave <code>Admin.2026</code>,
              o <code>administrativo</code> con <code>Atep.2026</code>.</div>`
          : ''}
      </form>
    </section>
  </div>`);

  const form = validarEnVivo(lugar.querySelector('form'));
  const error = form.querySelector('[data-error]');
  (usuarioSugerido ? form.elements.clave : form.elements.nombreUsuario).focus();

  // El enlace lleva el usuario escrito, para no tener que escribirlo de nuevo.
  form.querySelector('[data-recuperar]').addEventListener('click', (e) => {
    const nombre = form.elements.nombreUsuario.value.trim();
    if (nombre) e.currentTarget.href = `#/recuperar?usuario=${encodeURIComponent(nombre)}`;
  });

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!formularioValido(form)) return;
    const datos = leerFormulario(form);
    try {
      const sesion = await mientrasEspera(form.querySelector('button'), () => post('/auth/login', datos));
      guardarSesion(sesion);
      // RN29: con una clave temporal, primero hay que cambiarla.
      location.hash = sesion.usuario.debeCambiarClave ? '/cuenta' : consulta.get('volver') || '/';
    } catch (err) {
      mostrarError(error, err);
      form.elements.clave.select();
    }
  });
}
