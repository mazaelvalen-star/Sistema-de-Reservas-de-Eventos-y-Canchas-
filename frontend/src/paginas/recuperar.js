// Recuperar la clave olvidada (RN29, corrección de la cátedra del 01/12/2026). Se usa sin iniciar
// sesión, en dos pasos:
//   1. Se escribe el nombre de usuario y la API manda un código de 6 números al email del empleado
//      (POST /api/auth/recuperar). La respuesta es la misma exista o no el usuario: así nadie puede
//      averiguar qué usuarios hay probando nombres.
//   2. Se escribe el código y la clave nueva (POST /api/auth/recuperar/confirmar). El código vale 15
//      minutos, una sola vez y con 5 intentos; pedir uno nuevo anula el anterior.
// Si el empleado no tiene email, el administrador le pone una clave temporal desde Usuarios, y al
// entrar con ella el sistema le pide que la cambie.

import { post } from '../api.js';
import { html } from '../html.js';
import { logoCancha } from '../navegacion.js';
import { avisar, leerFormulario, limpiarError, mientrasEspera, mostrarErrorEnFormulario } from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';
import { ladoDeLaCancha } from './login.js';

export default async function recuperar(lugar, { consulta }) {
  let nombreUsuario = consulta.get('usuario') ?? '';

  /** Dibuja un paso: el formulario y qué hacer al mandarlo. */
  function dibujar(contenido, alMandar) {
    lugar.innerHTML = String(html`<div class="login">
      ${ladoDeLaCancha()}
      <section class="login-formulario">
        <form novalidate>
          <div style="color:var(--cancha);margin-bottom:1.25rem">${logoCancha}</div>
          ${contenido}
        </form>
      </section>
    </div>`);
    const form = validarEnVivo(lugar.querySelector('form'));
    const caja = form.querySelector('[data-error]');
    form.querySelector('[data-paso-codigo]')?.addEventListener('click', (e) => {
      e.preventDefault();
      nombreUsuario = form.elements.nombreUsuario?.value.trim() || nombreUsuario;
      pasoCodigo(null);
    });
    form.querySelector('[data-paso-usuario]')?.addEventListener('click', (e) => {
      e.preventDefault();
      nombreUsuario = form.elements.nombreUsuario?.value.trim() || nombreUsuario;
      pasoUsuario();
    });
    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      limpiarError(caja);
      if (!formularioValido(form)) return;
      try {
        await alMandar(form, leerFormulario(form));
      } catch (err) {
        mostrarErrorEnFormulario(form, caja, err);
        // Con un código equivocado o vencido, se vuelve a escribir solo el código.
        if (err?.regla === 'CODIGO') form.elements.codigo?.select();
      }
    });
    // El foco va al primer dato que falta escribir.
    ([...form.querySelectorAll('input')].find((i) => !i.value) ?? form.querySelector('input'))?.focus();
  }

  // ---------------------------------------------------------------- paso 1: pedir el código
  function pasoUsuario() {
    dibujar(
      html`<h2>Recuperar la clave</h2>
        <p class="secundario">Escribí tu nombre de usuario. Si tenés un email cargado, te mandamos un código
          de 6 números para que pongas una clave nueva.</p>
        <div class="formulario">
          <label class="campo"><span>Usuario</span>
            <input name="nombreUsuario" autocomplete="username" required data-validar="usuario" maxlength="50"
              value="${nombreUsuario}" data-requerido="Escribí tu usuario." /></label>
          <div data-error hidden></div>
          <button class="boton boton-principal" type="submit">Mandarme el código</button>
          <p class="enlaces-chicos">
            <a class="enlace-chico" href="#/recuperar" data-paso-codigo>Ya tengo un código</a>
            <a class="enlace-chico" href="#/login">Volver a iniciar sesión</a>
          </p>
          <p class="nota">¿No tenés un email cargado? Pedile al administrador una clave temporal: cuando entres
            con ella, el sistema te va a pedir que la cambies por una que sepas solo vos.</p>
        </div>`,
      async (form, v) => {
        const respuesta = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
          post('/auth/recuperar', { nombreUsuario: v.nombreUsuario }),
        );
        nombreUsuario = v.nombreUsuario;
        pasoCodigo(respuesta?.mensaje);
      },
    );
  }

  // ---------------------------------------------------------------- paso 2: el código y la clave nueva
  function pasoCodigo(mensaje) {
    dibujar(
      html`<h2>Poner una clave nueva</h2>
        ${mensaje
          ? html`<div class="informacion" role="status"><p>${mensaje}</p></div>`
          : html`<p class="secundario">Escribí el código de 6 números que te llegó por email y tu clave nueva.</p>`}
        <div class="formulario">
          <label class="campo"><span>Usuario</span>
            <input name="nombreUsuario" autocomplete="username" required data-validar="usuario" maxlength="50"
              value="${nombreUsuario}" data-requerido="Escribí tu usuario." /></label>
          <label class="campo"><span>Código</span>
            <input name="codigo" autocomplete="one-time-code" required data-validar="codigo" placeholder="6 números"
              data-requerido="Escribí el código que te llegó por email." /></label>
          <label class="campo"><span>Clave nueva</span>
            <input name="claveNueva" type="password" autocomplete="new-password" required minlength="8" maxlength="100"
              data-requerido="Escribí la clave nueva." />
            <small>Al menos 8 caracteres.</small></label>
          <label class="campo"><span>Repetí la clave nueva</span>
            <input name="repetida" type="password" autocomplete="new-password" required data-igual-a="claveNueva"
              data-mensaje-igual="Las dos claves no coinciden." data-requerido="Repetí la clave nueva." /></label>
          <div data-error hidden></div>
          <button class="boton boton-principal" type="submit">Cambiar la clave</button>
          <p class="enlaces-chicos">
            <a class="enlace-chico" href="#/recuperar" data-paso-usuario>Pedir otro código</a>
            <a class="enlace-chico" href="#/login">Volver a iniciar sesión</a>
          </p>
          ${import.meta.env.DEV
            ? html`<div class="prueba">En la PC de desarrollo, si no hay un servidor de correo configurado, el email
                no sale: la API lo guarda como archivo en <code>src/AtepReservas.Api/correos-de-prueba</code>.
                Los dos usuarios de prueba tienen email.</div>`
            : ''}
        </div>`,
      async (form, v) => {
        await mientrasEspera(form.querySelector('button[type=submit]'), () =>
          post('/auth/recuperar/confirmar', { nombreUsuario: v.nombreUsuario, codigo: v.codigo, claveNueva: v.claveNueva }),
        );
        avisar('Listo: tu clave nueva ya vale. Entrá con ella.');
        location.hash = `/login?usuario=${encodeURIComponent(v.nombreUsuario)}`;
      },
    );
  }

  if (consulta.get('paso') === 'codigo') pasoCodigo(null);
  else pasoUsuario();
}
