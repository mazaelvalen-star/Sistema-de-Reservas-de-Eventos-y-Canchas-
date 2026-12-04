// Clientes (RF03 a RF06): búsqueda, alta, modificación y baja. Cada cliente es afiliado o no
// afiliado (RN08), y eso decide qué tarifa paga.
// Correcciones de la cátedra (01/12/2026): cada cliente guarda su fecha de alta y quién lo
// registró, y un estado activo o dado de baja (RN11): no se borra, conserva sus reservas y su
// historial. Los campos de números y de letras se validan mientras se escriben.

import { borrar, consulta, get, post, put } from '../api.js';
import { camposDomicilio, leerDomicilio, nombreCliente } from '../componentes.js';
import { fechaYHora, plata, rango } from '../formato.js';
import { html } from '../html.js';
import { lineaDeTiempo } from '../historial-vista.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import {
  abrirVentana,
  avisar,
  cargando,
  confirmar,
  estado,
  leerFormulario,
  limpiarError,
  mientrasEspera,
  mostrarError,
  mostrarErrorEnFormulario,
  vacio,
} from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

const estadoCliente = (c) =>
  c.activo ? html`<span class="estado estado-confirmada">Activo</span>` : html`<span class="estado estado-cancelada">De baja</span>`;

/** Abre el formulario de cliente. Sin cliente, es un alta. Devuelve el cliente guardado o undefined. */
export function editarCliente(cliente = null) {
  const c = cliente ?? {};
  return abrirVentana({
    titulo: cliente ? `Modificar a ${nombreCliente(cliente)}` : 'Cliente nuevo',
    ancho: 'ancha',
    contenido: html`<form class="formulario" novalidate>
      <div class="filas">
        <label class="campo"><span>Apellido</span><input name="apellido" value="${c.apellido ?? ''}" required maxlength="60" data-validar="nombre" autocomplete="off" /></label>
        <label class="campo"><span>Nombre</span><input name="nombre" value="${c.nombre ?? ''}" required maxlength="60" data-validar="nombre" autocomplete="off" /></label>
        <label class="campo"><span>DNI</span><input name="dni" value="${c.dni ?? ''}" required data-validar="dni" placeholder="Solo números" autocomplete="off" /></label>
      </div>
      <div class="filas">
        <label class="campo"><span>Teléfono</span><input name="telefono" value="${c.telefono ?? ''}" required data-validar="telefono" placeholder="3815550001" autocomplete="off" />
          <small>Solo números, con la característica.</small></label>
        <label class="campo"><span>Email</span><input name="email" type="email" value="${c.email ?? ''}" maxlength="120" data-validar="email" autocomplete="off" /></label>
      </div>
      <fieldset>
        <legend>Afiliación al gremio</legend>
        <div class="filas">
          <label class="tilde"><input type="checkbox" name="esAfiliado" ${c.esAfiliado ? 'checked' : ''} /> Es afiliado</label>
          <label class="campo"><span>N.º de afiliado</span><input name="nroAfiliado" value="${c.nroAfiliado ?? ''}" data-validar="nroAfiliado"
            data-requerido="Para registrarlo como afiliado hace falta su número de afiliado (RN08)." /></label>
        </div>
        <p class="nota" style="margin:.5rem 0 0">Los afiliados pagan la tarifa de afiliado (RN08).</p>
      </fieldset>
      ${camposDomicilio(c.domicilio)}
      <div data-error hidden></div>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">${cliente ? 'Guardar los cambios' : 'Registrar el cliente'}</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = validarEnVivo(ventana.querySelector('form'));
      const nro = form.elements.nroAfiliado;
      const sincronizar = () => {
        nro.disabled = !form.elements.esAfiliado.checked;
        nro.required = form.elements.esAfiliado.checked;
      };
      form.elements.esAfiliado.addEventListener('change', sincronizar);
      sincronizar();
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const caja = form.querySelector('[data-error]');
        limpiarError(caja);
        if (!formularioValido(form)) return mostrarError(caja, { message: 'Revisá los datos marcados en rojo.' });
        const v = leerFormulario(form);
        const cuerpo = {
          dni: v.dni,
          nombre: v.nombre,
          apellido: v.apellido,
          telefono: v.telefono,
          email: v.email || null,
          esAfiliado: v.esAfiliado,
          nroAfiliado: v.esAfiliado ? v.nroAfiliado || null : null,
          domicilio: leerDomicilio(v),
          activo: cliente ? cliente.activo : true,
        };
        try {
          const guardado = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            cliente ? put(`/clientes/${cliente.idCliente}`, cuerpo) : post('/clientes', cuerpo),
          );
          avisar(cliente ? `Datos de ${nombreCliente(guardado)} guardados.` : `${nombreCliente(guardado)} quedó registrado.`);
          cerrar(guardado);
        } catch (err) {
          mostrarErrorEnFormulario(form, caja, err);
        }
      });
    },
  });
}

function verCliente(cliente) {
  return abrirVentana({
    titulo: nombreCliente(cliente),
    ancho: 'ancha',
    contenido: html`<div class="resumen-reserva">
        <div class="dato"><span>DNI</span><strong>${cliente.dni}</strong></div>
        <div class="dato"><span>Teléfono</span><strong>${cliente.telefono}</strong></div>
        <div class="dato"><span>Email</span><strong>${cliente.email ?? 'Sin email'}</strong></div>
        <div class="dato"><span>Condición</span><strong>${cliente.esAfiliado ? `Afiliado ${cliente.nroAfiliado ?? ''}` : 'No afiliado'}</strong></div>
        <div class="dato"><span>Estado</span><strong>${estadoCliente(cliente)}</strong></div>
        <div class="dato"><span>Alta</span><strong>${fechaYHora(cliente.fechaAlta)}, por ${cliente.registradoPor}</strong></div>
      </div>
      <p class="secundario">${cliente.domicilio.calle} ${cliente.domicilio.numero}${cliente.domicilio.pisoDepto ? `, ${cliente.domicilio.pisoDepto}` : ''},
        ${cliente.domicilio.localidad}</p>
      <div class="pestanias" role="tablist">
        <button role="tab" aria-selected="true" data-ver="reservas">Reservas</button>
        <button role="tab" aria-selected="false" data-ver="historial">Historial de cambios</button>
      </div>
      <div data-lugar>${cargando()}</div>
      ${puede(PERMISOS.reservas) && cliente.activo ? html`<div class="acciones"><a class="boton boton-principal" href="#/reservas/nueva?cliente=${cliente.idCliente}">Nueva reserva para este cliente</a></div>` : ''}`,
    alAbrir: async (ventana, cerrar) => {
      ventana.querySelector('.acciones a')?.addEventListener('click', () => cerrar());
      const lugar = ventana.querySelector('[data-lugar]');
      const mostrarReservas = async () => {
        lugar.innerHTML = String(cargando());
        const lista = await get(`/reservas${consulta({ idCliente: cliente.idCliente })}`);
        lugar.innerHTML = String(
          lista.length
            ? html`<div class="tabla-envoltorio"><table><tbody>${lista.map(
                (r) => html`<tr class="clic" data-id="${r.idReserva}"><td>${rango(r.fechaHoraInicio, r.fechaHoraFin)}</td>
                  <td>${r.espacios.join(', ')}</td><td>${estado(r.estado)}</td><td class="numero">${plata(r.montoTotal)}</td></tr>`,
              )}</tbody></table></div>`
            : vacio('Todavía no tiene reservas.'),
        );
        lugar.querySelectorAll('tr[data-id]').forEach((fila) =>
          fila.addEventListener('click', () => {
            cerrar();
            ir(`/reservas/${fila.dataset.id}`);
          }),
        );
      };
      // RN31: quién lo dio de alta y quién cambió cada dato (por ejemplo, si pasó a ser afiliado).
      const mostrarHistorial = async () => {
        lugar.innerHTML = String(cargando());
        const filas = await get(`/clientes/${cliente.idCliente}/historial`);
        lugar.innerHTML = String(lineaDeTiempo([...filas].reverse(), { nombres: { id_cliente: { [cliente.idCliente]: nombreCliente(cliente) } } }));
      };
      ventana.querySelectorAll('[data-ver]').forEach((b) =>
        b.addEventListener('click', () => {
          ventana.querySelectorAll('[data-ver]').forEach((x) => x.setAttribute('aria-selected', String(x === b)));
          (b.dataset.ver === 'reservas' ? mostrarReservas : mostrarHistorial)().catch((err) => {
            lugar.innerHTML = String(html`<div class="error" role="alert"><p>${err.message}</p></div>`);
          });
        }),
      );
      await mostrarReservas();
    },
  });
}

export default async function clientes(lugar, { consulta: parametros }) {
  const buscar = parametros.get('buscar') ?? '';
  const todos = parametros.get('todos') === '1';
  lugar.innerHTML = String(cargando());
  const lista = await get(`/clientes${consulta({ buscar, activos: todos ? '' : 'true' })}`);
  lista.sort((a, b) => nombreCliente(a).localeCompare(nombreCliente(b), 'es'));
  const gestiona = puede(PERMISOS.clientes);

  lugar.innerHTML = String(html`
    ${cabecera(
      'Clientes',
      'Afiliados y no afiliados. Tocá un cliente para ver sus datos, sus reservas y su historial.',
      gestiona ? html`<button class="boton boton-principal" data-nuevo>Cliente nuevo</button>` : '',
    )}
    <form class="filtros" data-buscar>
      <label class="campo buscador"><span>Buscar</span>
        <input type="search" name="buscar" value="${buscar}" placeholder="Apellido, nombre o DNI" /></label>
      <label class="tilde"><input type="checkbox" name="todos" value="1" ${todos ? 'checked' : ''} /> Mostrar también los dados de baja</label>
      <button class="boton" type="submit">Buscar</button>
    </form>
    ${lista.length
      ? html`<div class="tabla-envoltorio"><table>
          <thead><tr><th>Cliente</th><th>DNI</th><th>Teléfono</th><th>Condición</th><th>Alta</th><th>Estado</th>${gestiona ? html`<th></th>` : ''}</tr></thead>
          <tbody>${lista.map(
            (c) => html`<tr class="clic ${c.activo ? '' : 'fila-baja'}" data-id="${c.idCliente}" tabindex="0">
              <td><strong>${nombreCliente(c)}</strong>${c.email ? html`<br /><span class="secundario">${c.email}</span>` : ''}</td>
              <td>${c.dni}</td>
              <td>${c.telefono}</td>
              <td>${c.esAfiliado ? html`Afiliado <span class="secundario">${c.nroAfiliado ?? ''}</span>` : 'No afiliado'}</td>
              <td>${fechaYHora(c.fechaAlta).slice(0, 10)}<br /><span class="secundario">por ${c.registradoPor}</span></td>
              <td>${estadoCliente(c)}</td>
              ${gestiona
                ? html`<td class="acciones-fila">
                    <button class="boton boton-chico" data-editar="${c.idCliente}">Modificar</button>
                    ${c.activo
                      ? html`<button class="boton boton-chico boton-texto" data-baja="${c.idCliente}">Dar de baja</button>`
                      : html`<button class="boton boton-chico" data-alta="${c.idCliente}">Volver a dar de alta</button>`}</td>`
                : ''}
            </tr>`,
          )}</tbody></table></div>`
      : vacio(buscar ? `No hay clientes con «${buscar}».` : 'Todavía no hay clientes.')}`);

  const volver = () => ir(`/clientes${consulta({ buscar, todos: todos ? '1' : '' })}`);
  const buscarCliente = (id) => lista.find((c) => String(c.idCliente) === String(id));
  lugar.querySelector('[data-buscar]').addEventListener('submit', (e) => {
    e.preventDefault();
    const v = leerFormulario(e.target);
    ir(`/clientes${consulta({ buscar: v.buscar, todos: v.todos ? '1' : '' })}`);
  });
  lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
    if (await editarCliente()) volver();
  });
  lugar.querySelectorAll('tr[data-id]').forEach((fila) => {
    fila.addEventListener('click', (e) => {
      if (e.target.closest('button')) return;
      verCliente(buscarCliente(fila.dataset.id));
    });
    fila.addEventListener('keydown', (e) => {
      if (e.key === 'Enter') verCliente(buscarCliente(fila.dataset.id));
    });
  });
  lugar.querySelectorAll('[data-editar]').forEach((b) =>
    b.addEventListener('click', async () => {
      if (await editarCliente(buscarCliente(b.dataset.editar))) volver();
    }),
  );
  // RN11: el cliente no se borra; queda dado de baja, con sus reservas y su historial.
  lugar.querySelectorAll('[data-baja]').forEach((b) =>
    b.addEventListener('click', async () => {
      const c = buscarCliente(b.dataset.baja);
      const si = await confirmar({
        titulo: 'Dar de baja al cliente',
        texto: `¿Dar de baja a ${nombreCliente(c)}? No se borra: sus reservas, sus pagos y su historial se conservan, pero no se le pueden registrar reservas nuevas hasta que se lo vuelva a dar de alta. Si tiene reservas o turnos fijos por delante, primero hay que cancelarlos (RN11).`,
        boton: 'Dar de baja',
        peligro: true,
      });
      if (!si) return;
      try {
        await borrar(`/clientes/${c.idCliente}`);
        avisar(`${nombreCliente(c)} quedó dado de baja.`);
        volver();
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
  lugar.querySelectorAll('[data-alta]').forEach((b) =>
    b.addEventListener('click', async () => {
      const c = buscarCliente(b.dataset.alta);
      const si = await confirmar({
        titulo: 'Volver a dar de alta',
        texto: `¿Volver a dar de alta a ${nombreCliente(c)}? Se le van a poder registrar reservas otra vez.`,
        boton: 'Dar de alta',
      });
      if (!si) return;
      try {
        await put(`/clientes/${c.idCliente}`, {
          dni: c.dni, nombre: c.nombre, apellido: c.apellido, telefono: c.telefono, email: c.email,
          esAfiliado: c.esAfiliado, nroAfiliado: c.nroAfiliado, domicilio: c.domicilio, activo: true,
        });
        avisar(`${nombreCliente(c)} está activo otra vez.`);
        volver();
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
}
