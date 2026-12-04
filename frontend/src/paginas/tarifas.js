// Tarifas (RF07, RF08, RF24): el precio de cada espacio para afiliados y para no afiliados.
// En las canchas es el precio de una hora (RN07). Cambiar un precio no borra el anterior: queda
// en el historial (RN27). Solo lo puede hacer un perfil con el permiso de tarifas (RN12).
// Desde el 01/12/2026 ningún cambio pisa al anterior, aunque sea el mismo día: el historial guarda
// la fecha y la hora de cada precio, quién lo cargó y el motivo (RN31). Antes de guardar, se
// pregunta, porque el precio nuevo cambia el de las reservas que no están pagadas del todo (RN21).

import { borrar, get, put } from '../api.js';
import { claseTipo, ordenarEspacios } from '../componentes.js';
import { fechaYHora, nombreCondicion, nombreTipo, plata } from '../formato.js';
import { html } from '../html.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { abrirVentana, avisar, cargando, confirmar, limpiarError, mientrasEspera, mostrarError, mostrarErrorEnFormulario, vacio } from '../ui.js';
import { formularioValido, validarEnVivo } from '../validacion.js';

const condiciones = ['Afiliado', 'NoAfiliado'];

function cambiarTarifa(espacio, condicion, actual) {
  return abrirVentana({
    titulo: `${espacio.nombre}: tarifa de ${nombreCondicion[condicion].toLowerCase()}`,
    contenido: html`<form class="formulario" novalidate>
      <label class="campo"><span>${espacio.tipo === 'Cancha' ? 'Precio por hora ($)' : 'Precio por evento ($)'}</span>
        <input name="monto" data-validar="entero" data-min="1" data-max="100000000" value="${actual?.monto ?? ''}" required placeholder="Solo números" /></label>
      <label class="campo"><span>Motivo (opcional)</span>
        <input name="motivo" maxlength="200" data-validar="libre" placeholder="Por ejemplo: aumento de diciembre" />
        <small>Queda en el historial de cambios, junto con tu usuario.</small></label>
      <p class="nota">El precio nuevo vale desde ahora y el anterior queda en el historial (RN27). Las reservas que todavía
        no están pagadas del todo pasan al precio nuevo; las pagadas conservan el suyo (RN21).</p>
      <div data-error hidden></div>
      <div class="acciones">
        ${actual ? html`<button type="button" class="boton boton-texto" data-quitar style="margin-right:auto">Quitar la tarifa</button>` : ''}
        <button type="button" class="boton" data-cancelar>Volver</button>
        <button type="submit" class="boton boton-principal">Guardar el precio</button>
      </div>
    </form>`,
    alAbrir: (ventana, cerrar) => {
      const form = validarEnVivo(ventana.querySelector('form'));
      const caja = form.querySelector('[data-error]');
      form.addEventListener('submit', async (e) => {
        e.preventDefault();
        limpiarError(caja);
        if (!formularioValido(form)) return mostrarError(caja, { message: 'Revisá los datos marcados en rojo.' });
        const monto = Number(form.elements.monto.value);
        const motivo = form.elements.motivo.value.trim() || null;
        const si = await confirmar({
          titulo: 'Cambiar el precio',
          texto: `${espacio.nombre}, ${nombreCondicion[condicion].toLowerCase()}: ${actual ? `de ${plata(actual.monto)} a ` : ''}${plata(monto)}` +
            `${espacio.tipo === 'Cancha' ? ' por hora' : ''}, desde ahora. Las reservas que no están pagadas del todo pasan a este precio, ` +
            'y en cada una queda anotado el cambio con tu usuario. ¿Lo guardo?',
          boton: 'Guardar el precio',
        });
        if (!si) return;
        try {
          await mientrasEspera(form.querySelector('button[type=submit]'), () =>
            put(`/espacios/${espacio.idEspacio}/tarifas/${condicion}`, { monto, motivo }),
          );
          avisar(`Precio guardado: ${plata(monto)}.`);
          cerrar(true);
        } catch (err) {
          mostrarErrorEnFormulario(form, caja, err);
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
              <td>${fechaYHora(t.fechaDesde)}</td>
              <td>${t.fechaHasta ? fechaYHora(t.fechaHasta) : html`<span class="estado estado-confirmada">Vigente</span>`}</td>
              <td>${t.registradaPor}</td>
            </tr>`,
          )}</tbody></table></div>
          <p class="nota">Cada cambio es una fila, aunque haya dos en el mismo día: ningún precio se pisa ni se borra (RN27).
            El motivo de cada cambio está en el historial de cambios.</p>`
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
          <br /><span class="secundario">desde el ${fechaYHora(t.fechaDesde)}</span>`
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
