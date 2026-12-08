// Mi cuenta: quién inició sesión, qué puede hacer y el cambio de la propia clave.
//
// RN29: si el usuario entró con una clave temporal (la puso el administrador porque se la olvidó o
// porque recién se le dio el usuario), esta es la única pantalla que puede usar hasta que la cambie
// por una que sepa solo él. La API también lo frena: cualquier otro pedido responde 403.

import { get, put } from '../api.js';
import { fechaHora } from '../formato.js';
import { html } from '../html.js';
import { cabecera } from '../navegacion.js';
import { actualizarUsuario, PERMISOS, puede } from '../sesion.js';
import { avisar, cargando, leerFormulario, limpiarError, mientrasEspera, mostrarErrorEnFormulario } from '../ui.js';
import { formularioValido, marcarCampo, validarEnVivo } from '../validacion.js';

// Las descripciones de los permisos, por si el perfil no puede pedirlas a la API (GET /api/permisos
// pide el permiso de usuarios). Son las mismas que tiene la tabla permiso.
const conocidos = {
  CLIENTES_GESTIONAR: 'Registrar, modificar y dar de baja clientes',
  RESERVAS_GESTIONAR: 'Registrar, modificar y cancelar reservas y turnos fijos',
  PAGOS_REGISTRAR: 'Registrar pagos',
  TARIFAS_GESTIONAR: 'Definir, cambiar y quitar tarifas',
  ESPACIOS_GESTIONAR: 'Registrar, modificar y dar de baja espacios',
  MEDIOS_PAGO_GESTIONAR: 'Registrar, modificar y dar de baja medios de pago',
  USUARIOS_GESTIONAR: 'Gestionar empleados, usuarios y perfiles',
  EVENTOS_OFICIALES: 'Registrar eventos oficiales del gremio, que no se cobran',
  HISTORIAL_CONSULTAR: 'Consultar el historial de cambios de todo el sistema',
};

export default async function cuenta(lugar) {
  lugar.innerHTML = String(cargando());
  const yo = await get('/auth/yo');
  actualizarUsuario(yo); // por si un administrador le cambió el perfil o le puso una clave temporal
  const obligado = yo.debeCambiarClave;
  // Con la clave temporal, la API solo deja cambiarla: ni se piden las descripciones.
  const permisos = !obligado && puede(PERMISOS.usuarios) ? await get('/permisos').catch(() => []) : [];
  const describir = (codigo) => permisos.find((p) => p.codigo === codigo)?.descripcion ?? conocidos[codigo] ?? codigo;

  lugar.innerHTML = String(html`
    ${cabecera('Mi cuenta', `${yo.empleado}, usuario ${yo.nombreUsuario}.`)}
    ${obligado
      ? html`<div class="alerta" role="alert">
          <p><strong>Tenés que cambiar la clave.</strong> Entraste con una clave temporal que te dio el administrador.
          Elegí una nueva que sepas solo vos: hasta que la cambies, no podés usar el resto del sistema.</p>
        </div>`
      : ''}
    <div class="columnas">
      <section class="panel">
        <h2>Perfil ${yo.perfil}</h2>
        <p class="secundario">Último ingreso: ${yo.ultimoIngreso ? fechaHora(yo.ultimoIngreso) : 'ahora'}.</p>
        ${yo.permisos.length
          ? html`<p>Además de consultar, podés:</p><ul>${yo.permisos.map((c) => html`<li>${describir(c)}</li>`)}</ul>`
          : html`<p>Tu perfil solo puede consultar.</p>`}
        <p class="nota">${yo.tieneEmail
          ? 'Si te olvidás la clave, en la pantalla de inicio de sesión podés pedir un código: te llega a tu email.'
          : 'No tenés un email cargado: si te olvidás la clave, pedile al administrador una clave temporal.'}</p>
      </section>
      <form class="panel formulario" novalidate>
        <h2>Cambiar mi clave</h2>
        <label class="campo"><span>${obligado ? 'Clave temporal' : 'Clave actual'}</span>
          <input name="claveActual" type="password" autocomplete="current-password" required
            data-requerido="${obligado ? 'Escribí la clave temporal que te dio el administrador.' : 'Escribí tu clave actual.'}" /></label>
        <label class="campo"><span>Clave nueva</span>
          <input name="claveNueva" type="password" autocomplete="new-password" minlength="8" maxlength="100" required
            data-requerido="Escribí la clave nueva." />
          <small>Al menos 8 caracteres, distinta de la actual.</small></label>
        <label class="campo"><span>Repetí la clave nueva</span>
          <input name="repetida" type="password" autocomplete="new-password" required data-igual-a="claveNueva"
            data-mensaje-igual="Las dos claves nuevas no coinciden." data-requerido="Repetí la clave nueva." /></label>
        <div data-error hidden></div>
        <div class="acciones"><button class="boton boton-principal" type="submit">Cambiar la clave</button></div>
      </form>
    </div>`);

  const form = validarEnVivo(lugar.querySelector('form'));
  if (obligado) form.elements.claveActual.focus();
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const caja = form.querySelector('[data-error]');
    limpiarError(caja);
    if (!formularioValido(form)) return;
    const v = leerFormulario(form);
    if (v.claveNueva === v.claveActual) {
      marcarCampo(form.elements.claveNueva, 'La clave nueva tiene que ser distinta de la actual.');
      form.elements.claveNueva.focus();
      return;
    }
    try {
      await mientrasEspera(form.querySelector('button'), () => put('/auth/clave', { claveActual: v.claveActual, claveNueva: v.claveNueva }));
      form.reset();
      // La API ya sacó la marca de «tiene que cambiar la clave»: se actualiza la sesión.
      actualizarUsuario(await get('/auth/yo'));
      if (obligado) {
        avisar('Clave cambiada. Ya podés usar el sistema.');
        location.hash = '/';
      } else {
        avisar('Clave cambiada. La próxima vez entrá con la nueva.');
      }
    } catch (err) {
      mostrarErrorEnFormulario(form, caja, err);
      if (err?.regla === 'CLAVE_ACTUAL') form.elements.claveActual.select();
    }
  });
}
