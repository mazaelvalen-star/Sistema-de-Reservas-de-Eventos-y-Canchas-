// Mi cuenta: quién inició sesión, qué puede hacer y el cambio de la propia clave.

import { get, put } from '../api.js';
import { fechaHora } from '../formato.js';
import { html } from '../html.js';
import { cabecera } from '../navegacion.js';
import { actualizarUsuario, PERMISOS, puede } from '../sesion.js';
import { avisar, cargando, leerFormulario, limpiarError, mientrasEspera, mostrarError } from '../ui.js';

export default async function cuenta(lugar) {
  lugar.innerHTML = String(cargando());
  // GET /api/permisos pide el permiso de usuarios: sin él, ni se pide (respondería 403) y se usan
  // las descripciones de abajo.
  const [yo, permisos] = await Promise.all([
    get('/auth/yo'),
    puede(PERMISOS.usuarios) ? get('/permisos').catch(() => []) : [],
  ]);
  actualizarUsuario(yo); // por si un administrador le cambió el perfil
  const conocidos = {
    CLIENTES_GESTIONAR: 'Registrar, modificar y eliminar clientes',
    RESERVAS_GESTIONAR: 'Registrar, modificar y cancelar reservas y turnos fijos',
    PAGOS_REGISTRAR: 'Registrar pagos',
    TARIFAS_GESTIONAR: 'Definir, cambiar y quitar tarifas',
    ESPACIOS_GESTIONAR: 'Registrar, modificar y dar de baja espacios',
    MEDIOS_PAGO_GESTIONAR: 'Registrar, modificar y dar de baja medios de pago',
    USUARIOS_GESTIONAR: 'Gestionar empleados, usuarios y perfiles',
  };
  const describir = (codigo) => permisos.find((p) => p.codigo === codigo)?.descripcion ?? conocidos[codigo] ?? codigo;

  lugar.innerHTML = String(html`
    ${cabecera('Mi cuenta', `${yo.empleado}, usuario ${yo.nombreUsuario}.`)}
    <div class="columnas">
      <section class="panel">
        <h2>Perfil ${yo.perfil}</h2>
        <p class="secundario">Último ingreso: ${yo.ultimoIngreso ? fechaHora(yo.ultimoIngreso) : 'ahora'}.</p>
        ${yo.permisos.length
          ? html`<p>Además de consultar, podés:</p><ul>${yo.permisos.map((c) => html`<li>${describir(c)}</li>`)}</ul>`
          : html`<p>Tu perfil solo puede consultar.</p>`}
      </section>
      <form class="panel formulario" novalidate>
        <h2>Cambiar mi clave</h2>
        <label class="campo"><span>Clave actual</span><input name="claveActual" type="password" autocomplete="current-password" required /></label>
        <label class="campo"><span>Clave nueva</span><input name="claveNueva" type="password" autocomplete="new-password" minlength="8" required />
          <small>Al menos 8 caracteres.</small></label>
        <label class="campo"><span>Repetí la clave nueva</span><input name="repetida" type="password" autocomplete="new-password" required /></label>
        <div data-error hidden></div>
        <div class="acciones"><button class="boton boton-principal" type="submit">Cambiar la clave</button></div>
      </form>
    </div>`);

  const form = lugar.querySelector('form');
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const caja = form.querySelector('[data-error]');
    limpiarError(caja);
    const v = leerFormulario(form);
    if (v.claveNueva !== v.repetida) return mostrarError(caja, { message: 'Las dos claves nuevas no coinciden.' });
    try {
      await mientrasEspera(form.querySelector('button'), () => put('/auth/clave', { claveActual: v.claveActual, claveNueva: v.claveNueva }));
      form.reset();
      avisar('Clave cambiada. La próxima vez entrá con la nueva.');
    } catch (err) {
      mostrarError(caja, err);
    }
  });
}
