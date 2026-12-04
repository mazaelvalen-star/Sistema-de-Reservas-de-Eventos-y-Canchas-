// Usuarios, empleados y perfiles (RF21, RF25, RF26). Solo para quien tiene el permiso de
// gestionar usuarios. Nadie se borra: se da de baja (RN26), porque queda anotado en lo que registró.
// Correcciones de la cátedra (01/12/2026): cada empleado guarda su fecha de alta y su email, adonde
// le llega el código si se olvida la clave (RN29). La clave que pone el administrador es temporal:
// el usuario la tiene que cambiar al entrar.

import { borrar, get, post, put } from '../api.js';
import { camposDomicilio, leerDomicilio } from '../componentes.js';
import { fechaHora, fechaYHora, hora, leerFecha } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { usuario as usuarioActual } from '../sesion.js';
import {
  abrirVentana,
  avisar,
  cargando,
  confirmar,
  leerFormulario,
  limpiarError,
  mientrasEspera,
  mostrarError,
  mostrarErrorEnFormulario,
  opciones,
  vacio,
} from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

// ---------------------------------------------------------------- formularios

/**
 * Valida el formulario mientras se escribe y al mandarlo; si se pasa «pregunta», confirma antes
 * de mandar (devuelve true para seguir).
 */
function guardarCon(form, peticion, mensaje, cerrar, pregunta = null) {
  validarEnVivo(form);
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const caja = form.querySelector('[data-error]');
    limpiarError(caja);
    if (!formularioValido(form)) return mostrarError(caja, { message: 'Revisá los datos marcados en rojo.' });
    const datos = leerFormulario(form);
    if (pregunta && !(await pregunta(datos))) return;
    try {
      await mientrasEspera(form.querySelector('button[type=submit]'), () => peticion(datos));
      avisar(mensaje);
      cerrar(true);
    } catch (err) {
      mostrarErrorEnFormulario(form, caja, err);
    }
  });
}

const botones = (texto) => html`<div data-error hidden></div>
  <div class="acciones"><button type="button" class="boton" data-cancelar>Volver</button>
  <button type="submit" class="boton boton-principal">${texto}</button></div>`;

function nuevoUsuario(empleadosSinUsuario, perfiles) {
  return abrirVentana({
    titulo: 'Usuario nuevo',
    contenido: html`<form class="formulario" novalidate>
      <label class="campo"><span>Empleado</span>
        <select name="idEmpleado" required>${opciones(empleadosSinUsuario, (e) => e.idEmpleado, (e) => `${e.apellido}, ${e.nombre} (${e.cargo})`, '', 'Elegí el empleado')}</select>
        <small>Cada empleado tiene un solo usuario (S8). Si no está en la lista, primero registralo en Empleados.</small></label>
      <label class="campo"><span>Perfil</span>
        <select name="idPerfil" required>${opciones(perfiles, (p) => p.idPerfil, (p) => p.nombre, '', 'Elegí el perfil')}</select></label>
      <div class="filas">
        <label class="campo"><span>Nombre de usuario</span><input name="nombreUsuario" required maxlength="50" data-validar="usuario" autocomplete="off" placeholder="por ejemplo, sherrera" /></label>
        <label class="campo"><span>Clave inicial</span><input name="clave" type="password" required minlength="8" autocomplete="new-password" />
          <small>Al menos 8 caracteres. Es temporal: al entrar por primera vez, el sistema le pide cambiarla (RN29).</small></label>
      </div>
      ${botones('Crear el usuario')}
    </form>`,
    alAbrir: (v, cerrar) =>
      guardarCon(
        v.querySelector('form'),
        (d) => post('/usuarios', { ...d, idEmpleado: Number(d.idEmpleado), idPerfil: Number(d.idPerfil) }),
        'Usuario creado. Al entrar con la clave inicial, el sistema le va a pedir que la cambie.',
        cerrar,
      ),
  });
}

function editarUsuario(u, perfiles) {
  const propio = u.idUsuario === usuarioActual()?.idUsuario;
  return abrirVentana({
    titulo: `Usuario ${u.nombreUsuario}`,
    contenido: html`<form class="formulario" novalidate>
      <p class="secundario">${u.empleado}. ${propio ? 'Es tu usuario: no podés cambiarte el perfil ni darte de baja.' : ''}</p>
      <label class="campo"><span>Perfil</span><select name="idPerfil" ${propio ? 'disabled' : ''}>${opciones(perfiles, (p) => p.idPerfil, (p) => p.nombre, u.idPerfil)}</select></label>
      <label class="tilde"><input type="checkbox" name="activo" ${u.activo ? 'checked' : ''} ${propio ? 'disabled' : ''} /> Puede iniciar sesión</label>
      ${botones('Guardar los cambios')}
    </form>`,
    alAbrir: (v, cerrar) =>
      guardarCon(v.querySelector('form'), (d) => put(`/usuarios/${u.idUsuario}`, { idPerfil: Number(d.idPerfil ?? u.idPerfil), activo: d.activo ?? u.activo }), 'Usuario modificado.', cerrar),
  });
}

// RN29: para quien se olvidó la clave y no tiene email, o quedó bloqueado (RN30). La clave que pone
// el administrador es temporal: el usuario la tiene que cambiar al entrar, así nadie más la conoce.
function claveNueva(u) {
  return abrirVentana({
    titulo: `Clave temporal para ${u.nombreUsuario}`,
    ancho: 'chica',
    contenido: html`<form class="formulario" novalidate>
      <p class="secundario">Para cuando se olvida la clave y no la puede recuperar por email, o quedó bloqueado. La clave no se
        puede ver, solo reemplazar.</p>
      <label class="campo"><span>Clave temporal</span><input name="claveNueva" type="password" required minlength="8" autocomplete="new-password" />
        <small>Al menos 8 caracteres. Al entrar, el sistema le va a pedir que la cambie por una propia.</small></label>
      ${botones('Poner la clave temporal')}
    </form>`,
    alAbrir: (v, cerrar) =>
      guardarCon(v.querySelector('form'), (d) => put(`/usuarios/${u.idUsuario}/clave`, d), 'Clave temporal puesta. Dásela en persona.', cerrar,
        () => confirmar({
          titulo: 'Poner una clave temporal',
          texto: `${u.nombreUsuario} va a poder entrar solo con la clave temporal, y lo primero que va a tener que hacer es cambiarla. Queda en el historial que se la pusiste vos.`,
          boton: 'Poner la clave',
        })),
  });
}

function editarEmpleado(empleado = null) {
  const e = empleado ?? {};
  return abrirVentana({
    titulo: empleado ? `Modificar a ${empleado.apellido}, ${empleado.nombre}` : 'Empleado nuevo',
    ancho: 'ancha',
    contenido: html`<form class="formulario" novalidate>
      <div class="filas">
        <label class="campo"><span>Apellido</span><input name="apellido" value="${e.apellido ?? ''}" required maxlength="60" data-validar="nombre" /></label>
        <label class="campo"><span>Nombre</span><input name="nombre" value="${e.nombre ?? ''}" required maxlength="60" data-validar="nombre" /></label>
        <label class="campo"><span>DNI</span><input name="dni" value="${e.dni ?? ''}" required data-validar="dni" placeholder="Solo números" /></label>
      </div>
      <div class="filas">
        <label class="campo"><span>Cargo</span><input name="cargo" value="${e.cargo ?? ''}" required maxlength="60" data-validar="cargo" placeholder="Recepcionista, administrativo…" /></label>
        <label class="campo"><span>Teléfono</span><input name="telefono" value="${e.telefono ?? ''}" data-validar="telefono" placeholder="3815550001" /></label>
        <label class="campo"><span>Email</span><input name="email" type="email" value="${e.email ?? ''}" maxlength="120" data-validar="email" />
          <small>Si se olvida la clave, le llega el código acá (RN29).</small></label>
      </div>
      ${empleado ? html`<p class="secundario" style="margin:0">Empleado desde el ${fechaYHora(e.fechaAlta).slice(0, 10)}.</p>` : ''}
      ${camposDomicilio(e.domicilio)}
      ${botones(empleado ? 'Guardar los cambios' : 'Registrar el empleado')}
    </form>`,
    alAbrir: (v, cerrar) =>
      guardarCon(
        v.querySelector('form'),
        (d) => {
          const cuerpo = { dni: d.dni, nombre: d.nombre, apellido: d.apellido, telefono: d.telefono || null, email: d.email || null, cargo: d.cargo, domicilio: leerDomicilio(d), activo: empleado ? empleado.activo : true };
          return empleado ? put(`/empleados/${empleado.idEmpleado}`, cuerpo) : post('/empleados', cuerpo);
        },
        empleado ? 'Empleado modificado.' : 'Empleado registrado. Si va a usar el sistema, creale un usuario.',
        cerrar,
      ),
  });
}

function editarPerfil(perfil, permisos) {
  const tiene = new Set(perfil?.permisos ?? []);
  return abrirVentana({
    titulo: perfil ? `Permisos del perfil ${perfil.nombre}` : 'Perfil nuevo',
    ancho: 'ancha',
    contenido: html`<form class="formulario" novalidate>
      ${perfil ? '' : html`<div class="filas">
        <label class="campo"><span>Nombre</span><input name="nombre" required maxlength="50" data-validar="texto" /></label>
        <label class="campo"><span>Descripción</span><input name="descripcion" maxlength="200" data-validar="libre" /></label></div>`}
      <fieldset><legend>Qué puede hacer</legend>
        <p class="nota">Consultar no pide permiso: cualquier usuario ve reservas, clientes y precios. Los permisos son para registrar, cambiar o dar de baja.</p>
        <div class="permisos">${permisos.map(
          (p) => html`<label><input type="checkbox" name="permiso" value="${p.codigo}" ${tiene.has(p.codigo) ? 'checked' : ''} />
            <strong>${p.descripcion}</strong><span>${p.codigo}</span></label>`,
        )}</div>
      </fieldset>
      ${botones(perfil ? 'Guardar los permisos' : 'Crear el perfil')}
    </form>`,
    alAbrir: (v, cerrar) => {
      const form = validarEnVivo(v.querySelector('form'));
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const caja = form.querySelector('[data-error]');
        limpiarError(caja);
        if (!formularioValido(form)) return mostrarError(caja, { message: 'Revisá los datos marcados en rojo.' });
        const elegidos = [...form.querySelectorAll('input[name=permiso]:checked')].map((c) => c.value);
        // Cambiar permisos cambia lo que puede hacer cada usuario de ese perfil: se pregunta antes.
        if (perfil && !(await confirmar({
          titulo: 'Cambiar los permisos',
          texto: `${perfil.usuarios === 1 ? `El usuario con el perfil ${perfil.nombre} va` : `Los ${perfil.usuarios} usuarios con el perfil ${perfil.nombre} van`} a poder hacer solo lo marcado, desde su próximo pedido. Queda en el historial de cambios.`,
          boton: 'Guardar los permisos',
        }))) return;
        try {
          await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            perfil
              ? put(`/perfiles/${perfil.idPerfil}/permisos`, { permisos: elegidos })
              : post('/perfiles', { nombre: form.elements.nombre.value.trim(), descripcion: form.elements.descripcion.value.trim() || null, permisos: elegidos }),
          );
          avisar(perfil ? 'Permisos guardados. Valen desde el próximo pedido de cada usuario.' : 'Perfil creado.');
          cerrar(true);
        } catch (err) {
          mostrarErrorEnFormulario(form, caja, err);
        }
      });
    },
  });
}

/** Cómo está la cuenta: activa, de baja, bloqueada o esperando que cambie la clave temporal. */
function estadoUsuario(u) {
  if (!u.activo) return html`<span class="estado estado-cancelada">De baja</span>`;
  const bloqueado = u.bloqueadoHasta ? leerFecha(u.bloqueadoHasta) : null;
  return html`<span class="estado estado-confirmada">Activo</span>
    ${bloqueado ? html`<br /><span class="estado estado-vencida">Bloqueado hasta las ${hora(bloqueado)}</span>` : ''}
    ${u.debeCambiarClave ? html`<br /><span class="etiqueta">clave temporal</span>` : ''}`;
}

// ---------------------------------------------------------------- pantalla

export default async function usuarios(lugar, { consulta }) {
  const pestania = consulta.get('ver') ?? 'usuarios';
  lugar.innerHTML = String(cargando());
  const [listaUsuarios, empleados, perfiles, permisos] = await Promise.all([
    get('/usuarios'),
    get('/empleados'),
    get('/perfiles'),
    get('/permisos'),
  ]);
  const yo = usuarioActual()?.idUsuario;

  const tablaUsuarios = () => html`<div class="tabla-envoltorio"><table>
    <thead><tr><th>Usuario</th><th>Empleado</th><th>Perfil</th><th>Último ingreso</th><th>Estado</th><th></th></tr></thead>
    <tbody>${listaUsuarios.map(
      (u) => html`<tr>
        <td><strong>${u.nombreUsuario}</strong>${u.idUsuario === yo ? html` <span class="etiqueta">vos</span>` : ''}</td>
        <td>${u.empleado}</td>
        <td>${u.perfil}</td>
        <td>${u.ultimoIngreso ? fechaHora(u.ultimoIngreso) : html`<span class="secundario">Nunca entró</span>`}
          ${u.tieneEmail ? '' : html`<br /><span class="secundario">Sin email: no puede recuperar la clave solo</span>`}</td>
        <td>${estadoUsuario(u)}</td>
        <td class="acciones-fila">
          <button class="boton boton-chico" data-editar-usuario="${u.idUsuario}">Modificar</button>
          ${u.idUsuario !== yo ? html`<button class="boton boton-chico" data-clave="${u.idUsuario}">Clave temporal</button>` : ''}
          ${u.activo && u.idUsuario !== yo ? html`<button class="boton boton-chico boton-texto" data-baja-usuario="${u.idUsuario}">Dar de baja</button>` : ''}
        </td>
      </tr>`,
    )}</tbody></table></div>`;

  const tablaEmpleados = () => html`<div class="tabla-envoltorio"><table>
    <thead><tr><th>Empleado</th><th>DNI</th><th>Cargo</th><th>Alta</th><th>Usuario</th><th>Estado</th><th></th></tr></thead>
    <tbody>${empleados.map(
      (e) => html`<tr>
        <td><strong>${e.apellido}, ${e.nombre}</strong>${e.telefono ? html`<br /><span class="secundario">${e.telefono}</span>` : ''}
          ${e.email ? html`<br /><span class="secundario">${e.email}</span>` : ''}</td>
        <td>${e.dni}</td>
        <td>${e.cargo}</td>
        <td>${fechaYHora(e.fechaAlta).slice(0, 10)}</td>
        <td>${e.nombreUsuario ?? html`<span class="secundario">Sin usuario</span>`}</td>
        <td>${e.activo ? html`<span class="estado estado-confirmada">Activo</span>` : html`<span class="estado estado-cancelada">De baja</span>`}</td>
        <td class="acciones-fila">
          <button class="boton boton-chico" data-editar-empleado="${e.idEmpleado}">Modificar</button>
          ${e.activo ? html`<button class="boton boton-chico boton-texto" data-baja-empleado="${e.idEmpleado}">Dar de baja</button>` : ''}
        </td>
      </tr>`,
    )}</tbody></table></div>`;

  const nombrePermiso = (codigo) => permisos.find((p) => p.codigo === codigo)?.descripcion ?? codigo;
  const tablaPerfiles = () => html`<div class="pila">${perfiles.map(
    (p) => html`<section class="panel">
      <div class="panel-titulo"><h2>${p.nombre}</h2><button class="boton boton-chico" data-perfil="${p.idPerfil}">Cambiar permisos</button></div>
      ${p.descripcion ? html`<p class="secundario">${p.descripcion}</p>` : ''}
      <p class="secundario">${p.usuarios === 1 ? '1 usuario' : `${p.usuarios} usuarios`} con este perfil.</p>
      ${p.permisos.length ? html`<ul>${p.permisos.map((c) => html`<li>${nombrePermiso(c)}</li>`)}</ul>` : vacio('Sin permisos: solo puede consultar.')}
    </section>`,
  )}</div>`;

  const contenidos = { usuarios: tablaUsuarios, empleados: tablaEmpleados, perfiles: tablaPerfiles };
  const nuevos = {
    usuarios: html`<button class="boton boton-principal" data-nuevo="usuarios">Usuario nuevo</button>`,
    empleados: html`<button class="boton boton-principal" data-nuevo="empleados">Empleado nuevo</button>`,
    perfiles: html`<button class="boton boton-principal" data-nuevo="perfiles">Perfil nuevo</button>`,
  };

  lugar.innerHTML = String(html`
    ${cabecera('Usuarios', 'Quién usa el sistema y qué puede hacer cada uno. Cada usuario es de un empleado y tiene un perfil con sus permisos.', nuevos[pestania])}
    <div class="pestanias" role="tablist">
      ${['usuarios', 'empleados', 'perfiles'].map(
        (p) => html`<button role="tab" aria-selected="${p === pestania}" data-pestania="${p}">${{ usuarios: 'Usuarios', empleados: 'Empleados', perfiles: 'Perfiles y permisos' }[p]}</button>`,
      )}
    </div>
    ${contenidos[pestania]()}`);

  const volver = () => ir(`/usuarios?ver=${pestania}`);
  const usuarioDe = (id) => listaUsuarios.find((u) => String(u.idUsuario) === String(id));
  const empleadoDe = (id) => empleados.find((e) => String(e.idEmpleado) === String(id));

  lugar.querySelectorAll('[data-pestania]').forEach((b) => b.addEventListener('click', () => ir(`/usuarios?ver=${b.dataset.pestania}`)));
  lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
    const sinUsuario = empleados.filter((e) => e.activo && !e.nombreUsuario);
    const hecho =
      pestania === 'usuarios' ? await nuevoUsuario(sinUsuario, perfiles) : pestania === 'empleados' ? await editarEmpleado() : await editarPerfil(null, permisos);
    if (hecho) volver();
  });
  lugar.querySelectorAll('[data-editar-usuario]').forEach((b) =>
    b.addEventListener('click', async () => {
      if (await editarUsuario(usuarioDe(b.dataset.editarUsuario), perfiles)) volver();
    }),
  );
  lugar.querySelectorAll('[data-clave]').forEach((b) => b.addEventListener('click', () => claveNueva(usuarioDe(b.dataset.clave))));
  lugar.querySelectorAll('[data-baja-usuario]').forEach((b) =>
    b.addEventListener('click', async () => {
      const u = usuarioDe(b.dataset.bajaUsuario);
      if (!(await confirmar({ titulo: 'Dar de baja el usuario', texto: `${u.nombreUsuario} no va a poder iniciar sesión, y si tiene una sesión abierta se le corta. Lo que registró sigue a su nombre (RN26).`, boton: 'Dar de baja', peligro: true }))) return;
      try {
        await borrar(`/usuarios/${u.idUsuario}`);
        avisar('Usuario dado de baja.');
        volver();
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
  lugar.querySelectorAll('[data-editar-empleado]').forEach((b) =>
    b.addEventListener('click', async () => {
      if (await editarEmpleado(empleadoDe(b.dataset.editarEmpleado))) volver();
    }),
  );
  lugar.querySelectorAll('[data-baja-empleado]').forEach((b) =>
    b.addEventListener('click', async () => {
      const e = empleadoDe(b.dataset.bajaEmpleado);
      if (!(await confirmar({ titulo: 'Dar de baja el empleado', texto: `${e.apellido}, ${e.nombre} queda dado de baja${e.nombreUsuario ? `, y su usuario ${e.nombreUsuario} también` : ''} (RN26).`, boton: 'Dar de baja', peligro: true }))) return;
      try {
        await borrar(`/empleados/${e.idEmpleado}`);
        avisar('Empleado dado de baja.');
        volver();
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
  lugar.querySelectorAll('[data-perfil]').forEach((b) =>
    b.addEventListener('click', async () => {
      const perfil = perfiles.find((p) => String(p.idPerfil) === b.dataset.perfil);
      if (await editarPerfil(perfil, permisos)) volver();
    }),
  );
}
