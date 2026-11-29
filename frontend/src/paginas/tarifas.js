// Tarifas (RF07, RF08, RF24): el precio de cada espacio para afiliados y para no afiliados.
// En las canchas es el precio de una hora (RN07). Cambiar un precio no borra el anterior: queda
// en el historial (RN27). Solo lo puede hacer un perfil con el permiso de tarifas (RN12).

import { borrar, get, put } from '../api.js';
import { claseTipo, ordenarEspacios } from '../componentes.js';
import { fechaCorta, nombreCondicion, nombreTipo, plata } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { abrirVentana, avisar, cargando, confirmar, limpiarError, mientrasEspera, mostrarError, vacio } from '../ui.js';

const condiciones = ['Afiliado', 'NoAfiliado'];

function cambiarTarifa(espacio, condicion, actual) {
  return abrirVentana({
    titulo: `${espacio.nombre}: tarifa de ${nombreCondicion[condicion].toLowerCase()}`,
    contenido: html`<form class="formulario" novalidate>
      <label class="campo"><span>${espacio.tipo === 'Cancha' ? 'Precio por hora' : 'Precio por evento'}</span>
        <input name="monto" type="number" min="1" step="1" inputmode="numeric" value="${actual?.monto ?? ''}" required /></label>
      <p class="nota">El precio nuevo vale desde hoy y el anterior queda en el historial (RN27). Las reservas que todavía
        no están pagadas del todo pasan al precio nuevo; las pagadas conservan el suyo (RN21).</p>
      <div data-error hidden></div>
      <div class="acciones">
        ${actual ? html`<button type="button" class="boton boton-texto" data-quitar style="margin-right:auto">Quitar la tarifa</button>` : ''}
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">Guardar el precio</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = ventana.querySelector('form');
      const caja = form.querySelector('[data-error]');
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        limpiarError(caja);
        const monto = Number(form.elements.monto.value);
        if (!(monto > 0)) return mostrarError(caja, { message: 'El precio tiene que ser mayor a 0.' });
        try {
          await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            put(`/espacios/${espacio.idEspacio}/tarifas/${condicion}`, { monto }),
          );
          avisar('Precio guardado.');
          cerrar(true);
        } catch (err) {
          mostrarError(caja, err);
        }
      });
      form.querySelector('[data-quitar]')?.addEventListener('click', async () => {
        const si = await confirmar({
          titulo: 'Quitar la tarifa',
          texto: `Sin tarifa de ${nombreCondicion[condicion].toLowerCase()}, ${espacio.nombre} no se puede reservar para esa condición (RN07). El precio queda en el historial.`,
          boton: 'Quitar',
          peligro: true,
        });
        if (!si) return;
        try {
          await borrar(`/espacios/${espacio.idEspacio}/tarifas/${condicion}`);
          avisar('Tarifa quitada.');
          cerrar(true);
        } catch (err) {
          mostrarError(caja, err);
        }
      });
    },
  });
}

async function verHistorial(espacio) {
  const historial = await get(`/espacios/${espacio.idEspacio}/tarifas/historial`);
  return abrirVentana({
    titulo: `Historial de precios: ${espacio.nombre}`,
    ancho: 'ancha',
    contenido: historial.length
      ? html`<div class="tabla-envoltorio"><table>
          <thead><tr><th>Condición</th><th class="numero">Precio</th><th>Desde</th><th>Hasta</th><th>Lo cargó</th></tr></thead>
          <tbody>${historial.map(
            (t) => html`<tr>
              <td>${nombreCondicion[t.condicion]}</td>
              <td class="numero"><strong>${plata(t.monto)}</strong></td>
              <td>${fechaCorta(t.fechaDesde)}</td>
              <td>${t.fechaHasta ? fechaCorta(t.fechaHasta) : html`<span class="estado estado-confirmada">Vigente</span>`}</td>
              <td>${t.registradaPor}</td>
            </tr>`,
          )}</tbody></table></div>`
      : vacio('Este espacio todavía no tiene precios.'),
  });
}

export default async function tarifas(lugar) {
  lugar.innerHTML = String(cargando());
  const [espacios, lista] = await Promise.all([get('/espacios'), get('/tarifas')]);
  const gestiona = puede(PERMISOS.tarifas);
  const de = (idEspacio, condicion) => lista.find((t) => t.idEspacio === idEspacio && t.condicion === condicion);

  const celda = (e, c) => {
    const t = de(e.idEspacio, c);
    return html`<td class="numero">
      ${t ? html`<strong>${plata(t.monto)}</strong>${e.tipo === 'Cancha' ? html`<span class="secundario"> por hora</span>` : ''}
          <br /><span class="secundario">desde el ${fechaCorta(t.fechaDesde)}</span>`
        : html`<span class="no-libre">Sin tarifa</span>`}
      ${gestiona ? html`<br /><button class="boton boton-chico boton-texto" data-cambiar="${e.idEspacio}" data-condicion="${c}">${t ? 'Cambiar' : 'Definir'}</button>` : ''}
    </td>`;
  };

  lugar.innerHTML = String(html`
    ${cabecera(
      'Tarifas',
      gestiona
        ? 'El precio vigente de cada espacio. Los define el jefe del complejo y los carga la administración.'
        : 'El precio vigente de cada espacio. Para cambiarlos hace falta el permiso de tarifas (RN12).',
    )}
    <div class="tabla-envoltorio"><table>
      <thead><tr><th>Espacio</th><th class="numero">Afiliado</th><th class="numero">No afiliado</th><th></th></tr></thead>
      <tbody>${ordenarEspacios(espacios).map(
        (e) => html`<tr>
          <td><span class="tipo ${claseTipo(e.tipo)}"><strong>${e.nombre}</strong></span><br />
            <span class="secundario">${nombreTipo[e.tipo]}${e.habilitado ? '' : ', deshabilitado'}</span></td>
          ${condiciones.map((c) => celda(e, c))}
          <td class="acciones-fila"><button class="boton boton-chico" data-historial="${e.idEspacio}">Historial</button></td>
        </tr>`,
      )}</tbody>
    </table></div>`);

  const espacioDe = (id) => espacios.find((e) => String(e.idEspacio) === String(id));
  lugar.querySelectorAll('[data-cambiar]').forEach((b) =>
    b.addEventListener('click', async () => {
      const espacio = espacioDe(b.dataset.cambiar);
      if (await cambiarTarifa(espacio, b.dataset.condicion, de(espacio.idEspacio, b.dataset.condicion))) ir('/tarifas');
    }),
  );
  lugar.querySelectorAll('[data-historial]').forEach((b) =>
    b.addEventListener('click', () => verHistorial(espacioDe(b.dataset.historial))),
  );
}
