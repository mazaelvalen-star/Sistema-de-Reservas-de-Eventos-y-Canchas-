// Espacios (RF12 a RF14): el salón, los quinchos, la cantina y las canchas. Un espacio no se
// borra: se deshabilita, y deja de ofrecerse para reservas nuevas.
// Cada espacio tiene su seña mínima (RN15, 29/11/2026), salvo las canchas, que no llevan (RN20).
// Los números (capacidad y seña) solo aceptan números, y el nombre, letras, números y signos comunes
// (corrección de la cátedra, 01/12/2026). Cada cambio queda en el historial (RN31).

import { borrar, get, post, put } from '../api.js';
import { claseTipo, ordenarEspacios } from '../componentes.js';
import { nombreTipo, plata } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import {
  abrirVentana,
  avisar,
  cargando,
  confirmar,
  leerFormulario,
  limpiarError,
  mientrasEspera,
  mostrarErrorEnFormulario,
  opciones,
} from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

const tipos = ['Salon', 'Quincho', 'Cantina', 'Cancha'];

function editarEspacio(espacio = null) {
  const e = espacio ?? { habilitado: true };
  return abrirVentana({
    titulo: espacio ? `Modificar ${espacio.nombre}` : 'Espacio nuevo',
    contenido: html`<form class="formulario" novalidate>
      <div class="filas">
        <label class="campo"><span>Nombre</span><input name="nombre" value="${e.nombre ?? ''}" required maxlength="60" data-validar="texto" /></label>
        <label class="campo"><span>Tipo</span><select name="tipo" required data-requerido="Elegí el tipo de espacio.">${opciones(tipos, (t) => t, (t) => nombreTipo[t], e.tipo, 'Elegí el tipo')}</select></label>
        <label class="campo"><span>Capacidad (personas)</span><input name="capacidad" data-validar="entero" data-min="1" data-max="5000" value="${e.capacidad ?? ''}" required placeholder="Solo números" /></label>
        <label class="campo" data-campo-senia><span>Seña mínima ($)</span><input name="seniaMinima" data-validar="entero" data-min="1" data-max="100000000" value="${e.seniaMinima ?? ''}" placeholder="Solo números"
          data-requerido="Escribí la seña mínima: el salón, los quinchos y la cantina la llevan (RN15)." />
          <small>Lo mínimo que hay que dejar para reservarlo (RN15).</small></label>
      </div>
      <label class="campo"><span>Descripción</span><textarea name="descripcion" maxlength="300" data-validar="libre">${e.descripcion ?? ''}</textarea></label>
      <label class="tilde"><input type="checkbox" name="habilitado" ${e.habilitado ? 'checked' : ''} /> Se puede reservar</label>
      <div data-error hidden></div>
      <div class="acciones">
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">${espacio ? 'Guardar los cambios' : 'Registrar el espacio'}</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = validarEnVivo(ventana.querySelector('form'));
      // RN20: las canchas no llevan seña, así que el campo solo aparece para los demás espacios.
      const campoSenia = form.querySelector('[data-campo-senia]');
      const mostrarSenia = () => {
        const esCancha = form.tipo.value === 'Cancha';
        campoSenia.hidden = esCancha;
        form.seniaMinima.required = !esCancha && form.tipo.value !== '';
      };
      form.tipo.addEventListener('change', mostrarSenia);
      mostrarSenia();
      form.addEventListener('submit', async (ev) => {
        ev.preventDefault();
        const caja = form.querySelector('[data-error]');
        limpiarError(caja);
        if (!formularioValido(form)) return;
        const v = leerFormulario(form);
        const cuerpo = {
          nombre: v.nombre,
          tipo: v.tipo || null,
          capacidad: Number(v.capacidad),
          descripcion: v.descripcion || null,
          habilitado: v.habilitado,
          seniaMinima: v.tipo === 'Cancha' || v.seniaMinima === '' ? null : Number(v.seniaMinima),
        };
        try {
          await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            espacio ? put(`/espacios/${espacio.idEspacio}`, cuerpo) : post('/espacios', cuerpo),
          );
          avisar(espacio ? 'Espacio modificado.' : 'Espacio registrado. Acordate de cargarle las tarifas.');
          cerrar(true);
        } catch (err) {
          mostrarErrorEnFormulario(form, caja, err);
        }
      });
    },
  });
}

export default async function espacios(lugar) {
  lugar.innerHTML = String(cargando());
  const lista = ordenarEspacios(await get('/espacios'));
  const gestiona = puede(PERMISOS.espacios);

  lugar.innerHTML = String(html`
    ${cabecera('Espacios', 'Lo que se puede reservar en el complejo. Las canchas se cobran por hora; los demás, por evento.',
      gestiona ? html`<button class="boton boton-principal" data-nuevo>Espacio nuevo</button>` : '')}
    <div class="tabla-envoltorio"><table>
      <thead><tr><th>Espacio</th><th>Tipo</th><th class="numero">Capacidad</th><th class="numero">Seña mínima</th><th>Estado</th>${gestiona ? html`<th></th>` : ''}</tr></thead>
      <tbody>${lista.map(
        (e) => html`<tr>
          <td><strong>${e.nombre}</strong>${e.descripcion ? html`<br /><span class="secundario">${e.descripcion}</span>` : ''}</td>
          <td><span class="tipo ${claseTipo(e.tipo)}">${nombreTipo[e.tipo]}</span></td>
          <td class="numero">${e.capacidad} personas</td>
          <td class="numero">${e.seniaMinima ? plata(e.seniaMinima) : html`<span class="secundario">No lleva</span>`}</td>
          <td>${e.habilitado ? html`<span class="estado estado-confirmada">Habilitado</span>` : html`<span class="estado estado-cancelada">Deshabilitado</span>`}</td>
          ${gestiona
            ? html`<td class="acciones-fila"><button class="boton boton-chico" data-editar="${e.idEspacio}">Modificar</button>
                ${e.habilitado ? html`<button class="boton boton-chico boton-texto" data-deshabilitar="${e.idEspacio}">Deshabilitar</button>` : ''}</td>`
            : ''}
        </tr>`,
      )}</tbody>
    </table></div>`);

  const de = (id) => lista.find((e) => String(e.idEspacio) === String(id));
  lugar.querySelector('[data-nuevo]')?.addEventListener('click', async () => {
    if (await editarEspacio()) ir('/espacios');
  });
  lugar.querySelectorAll('[data-editar]').forEach((b) =>
    b.addEventListener('click', async () => {
      if (await editarEspacio(de(b.dataset.editar))) ir('/espacios');
    }),
  );
  lugar.querySelectorAll('[data-deshabilitar]').forEach((b) =>
    b.addEventListener('click', async () => {
      const e = de(b.dataset.deshabilitar);
      const si = await confirmar({
        titulo: 'Deshabilitar el espacio',
        texto: `${e.nombre} deja de ofrecerse para reservas nuevas. Las que ya tiene siguen en pie.`,
        boton: 'Deshabilitar',
        peligro: true,
      });
      if (!si) return;
      try {
        await borrar(`/espacios/${e.idEspacio}`);
        avisar('Espacio deshabilitado.');
        ir('/espacios');
      } catch (err) {
        avisar(err.message, 'error');
      }
    }),
  );
}
