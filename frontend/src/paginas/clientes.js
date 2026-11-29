// Clientes (RF01 a RF04): búsqueda, alta, modificación y baja. Cada cliente es afiliado o no
// afiliado (RN02), y eso decide qué tarifa paga.

import { borrar, consulta, get, post, put } from '../api.js';
import { camposDomicilio, leerDomicilio, nombreCliente } from '../componentes.js';
import { plata, rango } from '../formato.js';
import { html } from '../html.js';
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
  vacio,
} from '../ui.js';

/** Abre el formulario de cliente. Sin cliente, es un alta. Devuelve el cliente guardado o undefined. */
export function editarCliente(cliente = null) {
  const c = cliente ?? {};
  return abrirVentana({
    titulo: cliente ? `Modificar a ${nombreCliente(cliente)}` : 'Cliente nuevo',
    ancho: 'ancha',
    contenido: html`<form class="formulario" novalidate>
      <div class="filas">
        <label class="campo"><span>Apellido</span><input name="apellido" value="${c.apellido ?? ''}" required maxlength="60" /></label>
        <label class="campo"><span>Nombre</span><input name="nombre" value="${c.nombre ?? ''}" required maxlength="60" /></label>
        <label class="campo"><span>DNI</span><input name="dni" value="${c.dni ?? ''}" required inputmode="numeric" maxlength="8" placeholder="Sin puntos" /></label>
      </div>
      <div class="filas">
        <label class="campo"><span>Teléfono</span><input name="telefono" value="${c.telefono ?? ''}" required maxlength="25" /></label>
        <label class="campo"><span>Email</span><input name="email" type="email" value="${c.email ?? ''}" maxlength="120" /></label>
      </div>
      <fieldset>
        <legend>Afiliación al gremio</legend>
        <div class="filas">
          <label class="tilde"><input type="checkbox" name="esAfiliado" ${c.esAfiliado ? 'checked' : ''} /> Es afiliado</label>
          <label class="campo"><span>N.º de afiliado</span><input name="nroAfiliado" value="${c.nroAfiliado ?? ''}" maxlength="20" /></label>
        </div>
        <p class="nota" style="margin:.5rem 0 0">Los afiliados pagan la tarifa de afiliado (RN02).</p>
      </fieldset>
      ${camposDomicilio(c.domicilio)}
      <div data-error hidden></div>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">${cliente ? 'Guardar los cambios' : 'Registrar el cliente'}</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = ventana.querySelector('form');
      const nro = form.elements.nroAfiliado;
      const sincronizar = () => {
        nro.disabled = !form.elements.esAfiliado.checked;
      };
      form.elements.esAfiliado.addEventListener('change', sincronizar);
      sincronizar();
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const caja = form.querySelector('[data-error]');
        limpiarError(caja);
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
        };
        try {
          const guardado = await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            cliente ? put(`/clientes/${cliente.idCliente}`, cuerpo) : post('/clientes', cuerpo),
          );
          avisar(cliente ? 'Cliente modificado.' : `${nombreCliente(guardado)} quedó registrado.`);
          cerrar(guardado);
        } catch (err) {
          mostrarError(caja, err);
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
      </div>
      <p class="secundario">${cliente.domicilio.calle} ${cliente.domicilio.numero}${cliente.domicilio.pisoDepto ? `, ${cliente.domicilio.pisoDepto}` : ''},
        ${cliente.domicilio.localidad}</p>
      <h3 style="margin:1rem 0 .5rem">Reservas</h3>
      <div data-reservas>${cargando()}</div>
      ${puede(PERMISOS.reservas) ? html`<div class="acciones"><a class="boton boton-principal" href="#/reservas/nueva?cliente=${cliente.idCliente}">Nueva reserva para este cliente</a></div>` : ''}`,
    alAbrir: async (ventana, cerrar) => {
      ventana.querySelector('.acciones a')?.addEventListener('click', () => cerrar());
      const lista = await get(`/reservas${consulta({ idCliente: cliente.idCliente })}`);
      const lugar = ventana.querySelector('[data-reservas]');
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
    },
  });
}

export default async function clientes(lugar, { consulta: parametros }) {
  const buscar = parametros.get('buscar') ?? '';
  lugar.innerHTML = String(cargando());
  const lista = await get(`/clientes${consulta({ buscar })}`);
  lista.sort((a, b) => nombreCliente(a).localeCompare(nombreCliente(b), 'es'));
  const gestiona = puede(PERMISOS.clientes);

  lugar.innerHTML = String(html`
    ${cabecera(
      'Clientes',
      'Afiliados y no afiliados. Tocá un cliente para ver sus datos y sus reservas.',
      gestiona ? html`<button class="boton boton-principal" data-nuevo>Cliente nuevo</button>` : '',
    )}
    <form class="filtros" data-buscar>
      <label class="campo buscador"><span>Buscar</span>
        <input type="search" name="buscar" value="${buscar}" placeholder="Apellido, nombre o DNI" /></label>
      <button class="boton" type="submit">Buscar</button>
    </form>
    ${lista.length
      ? html`<div class="tabla-envoltorio"><table>
          <thead><tr><th>Cliente</th><th>DNI</th><th>Teléfono</th><th>Condición</th><th>Localidad</th>${gestiona ? html`<th></th>` : ''}</tr></thead>
          <tbody>${lista.map(
            (c) => html`<tr class="clic" data-id="${c.idCliente}" tabindex="0">
              <td><strong>${nombreCliente(c)}</strong>${c.email ? html`<br /><span class="secundario">${c.email}</span>` : ''}</td>
              <td>${c.dni}</td>
              <td>${c.telefono}</td>
              <td>${c.esAfiliado ? html`Afiliado <span class="secundario">${c.nroAfiliado ?? ''}</span>` : 'No afiliado'}</td>
              <td>${c.domicilio.localidad}</td>
              ${gestiona
                ? html`<td class="acciones-fila">
                    <button class="boton boton-chico" data-editar="${c.idCliente}">Modificar</button>
                    <button class="boton boton-chico boton-texto" data-eliminar="${c.idCliente}">Eliminar</button></td>`
                : ''}
            </tr>`,
          )}</tbody></table></div>`
      : vacio(buscar ? `No hay clientes con «${buscar}».` : 'Todavía no hay clientes.')}`);

  const buscarCliente = (id) => lista.find((c) => String(c.idCliente) === String(id));
  lugar.querySelector('[data-buscar]').addEventListener('submit', (e) => {
    e.preventDefault();
    ir(`/clientes${consulta(leerFormulario(e.target))}`);
  });
  lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
    if (await editarCliente()) ir(`/clientes${consulta({ buscar })}`);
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
      if (await editarCliente(buscarCliente(b.dataset.editar))) ir(`/clientes${consulta({ buscar })}`);
    }),
  );
  lugar.querySelectorAll('[data-eliminar]').forEach((b) =>
    b.addEventListener('click', async () => {
      const c = buscarCliente(b.dataset.eliminar);
      const si = await confirmar({
        titulo: 'Eliminar cliente',
        texto: `¿Eliminar a ${nombreCliente(c)}? Si tiene reservas, no se puede (RN11).`,
        boton: 'Eliminar',
        peligro: true,
      });
      if (!si) return;
      try {
        await borrar(`/clientes/${c.idCliente}`);
        avisar('Cliente eliminado.');
        ir(`/clientes${consulta({ buscar })}`);
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
}
