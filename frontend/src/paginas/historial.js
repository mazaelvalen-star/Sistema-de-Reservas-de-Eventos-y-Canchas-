// Historial de cambios de todo el sistema (RN31, corrección de la cátedra del 01/12/2026).
//
// Cada alta, cambio y baja queda registrada con quién la hizo, cuándo, los valores de antes y de
// después y el motivo. Así se ve, por ejemplo, si alguien bajó el precio de una reserva, la cobró y
// después lo volvió a subir: cada paso es una fila con su usuario y su hora.
//
// El historial lo escribe la API sola, en la misma transacción que cada cambio, y la base no deja
// modificarlo ni borrarlo. Esta pantalla solo lo muestra, con filtros que quedan en la dirección
// (#/historial?desde=...&tabla=tarifa), para poder volver atrás. Pide el permiso HISTORIAL_CONSULTAR.

import { consulta as armarConsulta, get } from '../api.js';
import { isoDia, leerFecha, sumarDias } from '../formato.js';
import { html } from '../html.js';
import { lineaDeTiempo, nombresPorId, TABLAS } from '../historial-vista.js';
import { cabecera, ir } from '../navegacion.js';
import { PERMISOS, puede } from '../sesion.js';
import { cargando, leerFormulario, opciones } from '../ui.js';
import { formularioValido, marcarCampo, validarEnVivo } from '../validacion.js';

/** Cuántos cambios se piden por búsqueda (la API devuelve como mucho 500). */
const LIMITE = 300;

export default async function historial(lugar, { consulta }) {
  lugar.innerHTML = String(cargando());

  // Sin filtros, la última semana.
  const filtros = {
    desde: consulta.get('desde') ?? isoDia(sumarDias(new Date(), -7)),
    hasta: consulta.get('hasta') ?? '',
    quien: consulta.get('quien') ?? '', // '' = todos, 'sistema' o el id de un usuario
    tabla: consulta.get('tabla') ?? '',
    registro: consulta.get('registro') ?? '',
  };

  const gestionaUsuarios = puede(PERMISOS.usuarios);
  const [filas, usuarios, perfiles, espacios, tiposPago] = await Promise.all([
    get(`/historial${armarConsulta({
      desde: filtros.desde,
      // «Hasta» incluye ese día entero: la API pide el momento en que termina.
      hasta: filtros.hasta ? isoDia(sumarDias(leerFecha(filtros.hasta), 1)) : '',
      idUsuario: /^\d+$/.test(filtros.quien) ? filtros.quien : '',
      soloSistema: filtros.quien === 'sistema' ? 'true' : '',
      tabla: filtros.tabla,
      idRegistro: filtros.tabla ? filtros.registro : '',
      limite: LIMITE,
    })}`),
    gestionaUsuarios ? get('/usuarios').catch(() => []) : [],
    gestionaUsuarios ? get('/perfiles').catch(() => []) : [],
    get('/espacios').catch(() => []),
    get('/tipos-pago').catch(() => []),
  ]);

  // Quién puede elegirse en el filtro: los usuarios del sistema o, si el perfil no puede verlos,
  // los que aparecen en lo encontrado.
  const personas = usuarios.length
    ? usuarios.map((u) => ({ id: u.idUsuario, texto: `${u.empleado} (${u.nombreUsuario})` }))
    : [...new Map(filas.filter((h) => h.idUsuario !== null).map((h) => [h.idUsuario, { id: h.idUsuario, texto: h.empleado ? `${h.empleado} (${h.usuario})` : h.usuario }])).values()];

  // El historial guarda ids: estos nombres son para mostrarlos legibles.
  const nombreDeUsuario = nombresPorId(usuarios, 'idUsuario', (u) => `${u.empleado} (${u.nombreUsuario})`);
  const nombres = {
    id_espacio: nombresPorId(espacios, 'idEspacio', (e) => e.nombre),
    id_tipo_pago: nombresPorId(tiposPago, 'idTipoPago', (t) => t.nombre),
    id_perfil: nombresPorId(perfiles, 'idPerfil', (p) => p.nombre),
    id_usuario: nombreDeUsuario,
    id_usuario_registro: nombreDeUsuario,
    id_usuario_alta: nombreDeUsuario,
  };

  const tablas = Object.entries(TABLAS).sort((a, b) => a[1].localeCompare(b[1], 'es'));
  const hayMas = filas.length >= LIMITE;

  lugar.innerHTML = String(html`
    ${cabecera('Historial de cambios', 'Todo lo que se dio de alta, se cambió o se dio de baja: quién, cuándo, de qué valor a qué valor y por qué. No se puede modificar ni borrar.')}
    <form class="filtros" novalidate>
      <label class="campo"><span>Desde</span><input type="date" name="desde" value="${filtros.desde}" /></label>
      <label class="campo"><span>Hasta</span><input type="date" name="hasta" value="${filtros.hasta}" /></label>
      <label class="campo"><span>Quién</span>
        <select name="quien">
          <option value="">Todos</option>
          <option value="sistema" ${filtros.quien === 'sistema' ? 'selected' : ''}>El sistema (automático)</option>
          ${opciones(personas, (p) => p.id, (p) => p.texto, filtros.quien)}
        </select></label>
      <label class="campo"><span>Qué</span>
        <select name="tabla">${opciones(tablas, ([t]) => t, ([, nombre]) => nombre.charAt(0).toUpperCase() + nombre.slice(1), filtros.tabla, 'Todo')}</select></label>
      <label class="campo campo-chico"><span>N.º de registro</span>
        <input name="registro" data-validar="entero" data-min="1" value="${filtros.registro}" placeholder="Opcional"
          ${filtros.tabla ? '' : 'disabled'} /></label>
      <button class="boton" type="submit">Buscar</button>
      <button class="boton boton-texto" type="button" data-limpiar>Limpiar</button>
    </form>
    <section class="panel">
      <p class="secundario">${filas.length
        ? `${filas.length === 1 ? 'Un cambio' : `${filas.length} cambios`}, del más nuevo al más viejo.${hayMas ? ' Hay más: acotá las fechas para ver los anteriores.' : ''}`
        : ''}</p>
      ${lineaDeTiempo(filas, { conRegistro: true, nombres, vacio: 'No hay cambios con estos filtros.' })}
    </section>`);

  const form = validarEnVivo(lugar.querySelector('form'));
  // El número de registro solo tiene sentido si se eligió qué (una reserva, un cliente, un precio).
  form.elements.tabla.addEventListener('change', () => {
    form.elements.registro.disabled = !form.elements.tabla.value;
    if (!form.elements.tabla.value) form.elements.registro.value = '';
  });
  form.querySelector('[data-limpiar]').addEventListener('click', () => ir('/historial'));
  form.addEventListener('submit', (e) => {
    e.preventDefault();
    if (!formularioValido(form)) return;
    const v = leerFormulario(form);
    if (v.desde && v.hasta && v.hasta < v.desde) {
      marcarCampo(form.elements.hasta, 'Tiene que ser el mismo día que «Desde» o uno posterior.');
      form.elements.hasta.focus();
      return;
    }
    // «desde» va aunque esté vacío: así se puede buscar sin fecha de inicio.
    const parametros = new URLSearchParams({ desde: v.desde ?? '' });
    for (const clave of ['hasta', 'quien', 'tabla', 'registro']) if (v[clave]) parametros.set(clave, v[clave]);
    ir(`/historial?${parametros}`);
  });
}
