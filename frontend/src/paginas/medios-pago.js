// Medios de pago (RF19): efectivo, transferencia y los que se sumen. Un medio ya usado no se
// borra: se desactiva y deja de ofrecerse al cobrar. El nombre acepta letras, números y signos
// comunes (corrección de la cátedra, 01/12/2026).

import { borrar, get, post, put } from '../api.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { abrirVentana, avisar, cargando, confirmar, leerFormulario, limpiarError, mientrasEspera, mostrarErrorEnFormulario } from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

function editarMedio(medio = null) {
  return abrirVentana({
    titulo: medio ? `Modificar ${medio.nombre}` : 'Medio de pago nuevo',
    ancho: 'chica',
    contenido: html`<form class="formulario" novalidate>
      <label class="campo"><span>Nombre</span><input name="nombre" value="${medio?.nombre ?? ''}" required maxlength="40" data-validar="texto" placeholder="Por ejemplo, Tarjeta de débito" /></label>
      <label class="tilde"><input type="checkbox" name="activo" ${medio?.activo === false ? '' : 'checked'} /> Se ofrece al cobrar</label>
      <div data-error hidden></div>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">Guardar</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = validarEnVivo(ventana.querySelector('form'));
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const caja = form.querySelector('[data-error]');
        limpiarError(caja);
        if (!formularioValido(form)) return;
        const v = leerFormulario(form);
        try {
          await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            medio ? put(`/tipos-pago/${medio.idTipoPago}`, v) : post('/tipos-pago', v),
          );
          avisar('Medio de pago guardado.');
          cerrar(true);
        } catch (err) {
          mostrarErrorEnFormulario(form, caja, err);
        }
      });
    },
  });
}

export default async function mediosPago(lugar) {
  lugar.innerHTML = String(cargando());
  const lista = await get('/tipos-pago');
  const gestiona = puede(PERMISOS.mediosPago);

  lugar.innerHTML = String(html`
    ${cabecera('Medios de pago', 'Cómo pueden pagar los clientes. Un mismo pago puede combinar varios medios.',
      gestiona ? html`<button class="boton boton-principal" data-nuevo>Medio de pago nuevo</button>` : '')}
    <div class="tabla-envoltorio" style="max-width:720px"><table>
      <thead><tr><th>Medio</th><th>Estado</th>${gestiona ? html`<th></th>` : ''}</tr></thead>
      <tbody>${lista.map(
        (m) => html`<tr>
          <td><strong>${m.nombre}</strong></td>
          <td>${m.activo ? html`<span class="estado estado-confirmada">Activo</span>` : html`<span class="estado estado-cancelada">Desactivado</span>`}</td>
          ${gestiona
            ? html`<td class="acciones-fila"><button class="boton boton-chico" data-editar="${m.idTipoPago}">Modificar</button>
                ${m.activo ? html`<button class="boton boton-chico boton-texto" data-desactivar="${m.idTipoPago}">Desactivar</button>` : ''}</td>`
            : ''}
        </tr>`,
      )}</tbody>
    </table></div>`);

  const de = (id) => lista.find((m) => String(m.idTipoPago) === String(id));
  lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
    if (await editarMedio()) ir('/medios-de-pago');
  });
  lugar.querySelectorAll('[data-editar]').forEach((b) =>
    b.addEventListener('click', async () => {
      if (await editarMedio(de(b.dataset.editar))) ir('/medios-de-pago');
    }),
  );
  lugar.querySelectorAll('[data-desactivar]').forEach((b) =>
    b.addEventListener('click', async () => {
      const m = de(b.dataset.desactivar);
      if (!(await confirmar({ titulo: 'Desactivar el medio de pago', texto: `${m.nombre} deja de ofrecerse al cobrar. Los pagos ya registrados no cambian.`, boton: 'Desactivar', peligro: true }))) return;
      try {
        await borrar(`/tipos-pago/${m.idTipoPago}`);
        avisar('Medio de pago desactivado.');
        ir('/medios-de-pago');
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
}
