// Cómo se muestra el historial de cambios (RN31, corrección de la cátedra del 01/12/2026): una
// línea de tiempo con cada alta, cambio y baja, quién la hizo, cuándo, los valores de antes y de
// después y el motivo. Lo usan el detalle de una reserva, la ficha de un cliente y la pantalla
// Historial. El historial lo escribe la API sola: acá solo se muestra.

import { fechaCorta, fechaYHora, nombreCondicion, nombreTipo, plata } from './formato.js';
import { html } from './html.js';

const nombresTabla = {
  reserva: 'reserva',
  reserva_espacio: 'espacio de una reserva',
  pago: 'pago',
  detalle_pago: 'medio de un pago',
  cliente: 'cliente',
  domicilio: 'domicilio',
  empleado: 'empleado',
  usuario: 'usuario',
  perfil: 'perfil',
  perfil_permiso: 'permiso de un perfil',
  espacio: 'espacio',
  tarifa: 'precio',
  tipo_pago: 'medio de pago',
  turno_fijo: 'turno fijo',
  recuperacion_clave: 'código para recuperar la clave',
};
export const TABLAS = nombresTabla;

const nombresCampo = {
  id_cliente: 'Cliente', id_espacio: 'Espacio', id_tipo_pago: 'Medio', id_pago: 'Pago', id_reserva: 'Reserva',
  id_turno_fijo: 'Turno fijo', id_usuario_registro: 'Registró', id_usuario_alta: 'Responsable del alta',
  id_empleado: 'Empleado', id_perfil: 'Perfil', id_permiso: 'Permiso', id_usuario: 'Usuario',
  fecha_hora_inicio: 'Inicio', fecha_hora_fin: 'Fin', lleva_decoracion: 'Ingresan a decorar',
  ingreso_decoracion: 'Ingreso para decorar', tipo_evento: 'Evento', cantidad_invitados: 'Invitados',
  cantidad_mesas: 'Mesas', sillas_por_mesa: 'Sillas por mesa', detalle_armado: 'Otros pedidos del armado',
  monto_total: 'Total', evento_oficial: 'Evento oficial', estado: 'Estado', fecha_registro: 'Registrada el',
  nro_ticket: 'Ticket', fecha: 'Fecha', concepto: 'Concepto', monto: 'Monto',
  dni: 'DNI', nombre: 'Nombre', apellido: 'Apellido', telefono: 'Teléfono', email: 'Email', es_afiliado: 'Afiliado',
  nro_afiliado: 'N.º de afiliado', activo: 'Activo', fecha_alta: 'Fecha de alta', tipo_titular: 'Es de un',
  calle: 'Calle', numero: 'Número', piso_depto: 'Piso y depto.', barrio: 'Barrio', localidad: 'Localidad',
  codigo_postal: 'Código postal', cargo: 'Cargo', nombre_usuario: 'Usuario', clave_hash: 'Clave',
  debe_cambiar_clave: 'Debe cambiar la clave', bloqueado_hasta: 'Bloqueado hasta', tipo: 'Tipo',
  descripcion: 'Descripción', capacidad: 'Capacidad', habilitado: 'Se puede reservar', senia_minima: 'Seña mínima',
  condicion: 'Condición', fecha_desde: 'Vale desde', fecha_hasta: 'Vale hasta', primer_inicio: 'Primer turno',
  primer_fin: 'Hasta', fecha_baja: 'Fecha de baja', codigo_hash: 'Código', fecha_solicitud: 'Pedido el',
  vence: 'Vence', intentos: 'Intentos', usado: 'Usado',
};

const montos = new Set(['monto_total', 'monto', 'senia_minima']);
const conHora = /^(fecha_hora|fecha_registro|fecha_alta|fecha_desde|fecha_hasta|fecha_solicitud|fecha$|ingreso_decoracion|vence|bloqueado_hasta|primer_)/;

// En un alta no se muestran los datos que ya se ven en otro lado o que no dicen nada.
const ocultosEnAlta = new Set(['id_reserva', 'id_pago', 'id_usuario_registro', 'id_usuario_alta', 'fecha_registro', 'fecha_alta', 'fecha', 'tipo_titular']);

/**
 * Un valor del historial, legible. «nombres» trae, si se tienen, los nombres de lo que el historial
 * guarda con su id: { id_espacio: { 1: 'Salón principal' }, id_tipo_pago: {...}, ... }.
 */
function valor(campo, v, nombres) {
  if (v === null || v === undefined || v === '') return '—';
  if (campo.endsWith('_hash')) return 'oculta';
  if (typeof v === 'boolean') return v ? 'Sí' : 'No';
  if (montos.has(campo)) return plata(v);
  if (conHora.test(campo)) return fechaYHora(v);
  if (campo === 'fecha_baja') return fechaCorta(v);
  if (campo === 'condicion') return nombreCondicion[v] ?? v;
  if (campo === 'tipo') return nombreTipo[v] ?? v;
  if (campo === 'estado' && v === 'Pendiente') return 'Pendiente de seña';
  const nombre = nombres?.[campo]?.[v];
  return nombre ? `${nombre}` : String(v);
}

const cambio = (h, campo) => h.cambios.find((c) => c.campo === campo);

/** Qué pasó, en una frase. */
function titulo(h) {
  const estado = cambio(h, 'estado');
  const activo = cambio(h, 'activo');
  switch (`${h.tabla}:${h.accion}`) {
    case 'reserva:Alta':
      return 'Registró la reserva';
    case 'reserva:Modificacion':
      if (estado?.despues === 'Cancelada') return 'Canceló la reserva';
      if (estado?.despues === 'Confirmada') return 'La reserva quedó confirmada';
      if (estado?.despues === 'Vencida') return 'La reserva venció sin seña';
      if (h.cambios.length === 1 && cambio(h, 'monto_total')) return 'Cambió el total de la reserva';
      return 'Modificó la reserva';
    case 'reserva_espacio:Alta':
      return 'Incluye el espacio';
    case 'pago:Alta':
      return 'Registró un pago';
    case 'detalle_pago:Alta':
      return 'Parte del pago';
    case 'cliente:Alta':
      return 'Dio de alta al cliente';
    case 'cliente:Modificacion':
      if (activo?.despues === false) return 'Dio de baja al cliente';
      if (activo?.despues === true) return 'Volvió a dar de alta al cliente';
      return 'Modificó los datos del cliente';
    case 'domicilio:Alta':
      return 'Cargó el domicilio';
    case 'domicilio:Modificacion':
      return 'Cambió el domicilio';
    case 'tarifa:Alta':
      return 'Cargó un precio';
    case 'tarifa:Modificacion':
      return cambio(h, 'fecha_hasta') ? 'Un precio dejó de valer' : 'Modificó un precio';
    case 'usuario:Modificacion':
      if (cambio(h, 'clave_hash')) return 'Cambio de clave';
      if (cambio(h, 'bloqueado_hasta')) return cambio(h, 'bloqueado_hasta').despues ? 'Usuario bloqueado' : 'Bloqueo levantado';
      return 'Modificó el usuario';
    case 'recuperacion_clave:Alta':
      return 'Se pidió un código para recuperar la clave';
    default: {
      const que = nombresTabla[h.tabla] ?? h.tabla;
      if (h.accion === 'Alta') return `Alta de ${que}`;
      if (h.accion === 'Baja') return `Baja de ${que}`;
      return `Cambio en ${que}`;
    }
  }
}

const quien = (h) => (h.idUsuario === null ? 'El sistema' : h.empleado ? `${h.empleado.split(', ').reverse().join(' ')} (${h.usuario})` : h.usuario);

/** Los campos de una fila: en un alta, el valor con que se cargó; en un cambio, de antes a después. */
function detalle(h, nombres) {
  if (h.accion === 'Alta') {
    const visibles = h.cambios.filter((c) => !ocultosEnAlta.has(c.campo) && !(c.despues === false));
    if (!visibles.length) return '';
    return html`<ul class="historial-cambios">${visibles.map(
      (c) => html`<li><span>${nombresCampo[c.campo] ?? c.campo}:</span> ${valor(c.campo, c.despues, nombres)}</li>`,
    )}</ul>`;
  }
  if (h.accion === 'Baja') {
    return html`<ul class="historial-cambios">${h.cambios.map(
      (c) => html`<li><span>${nombresCampo[c.campo] ?? c.campo}:</span> ${valor(c.campo, c.antes, nombres)}</li>`,
    )}</ul>`;
  }
  return html`<ul class="historial-cambios">${h.cambios.map(
    (c) => html`<li><span>${nombresCampo[c.campo] ?? c.campo}:</span>
      <del>${valor(c.campo, c.antes, nombres)}</del> → <ins>${valor(c.campo, c.despues, nombres)}</ins></li>`,
  )}</ul>`;
}

/**
 * La línea de tiempo. Opciones: nombres (ver valor), conRegistro (agrega a qué registro corresponde
 * cada fila, con un enlace si es de una reserva) y vacio (el texto si no hay nada).
 */
export function lineaDeTiempo(filas, { nombres = {}, conRegistro = false, vacio = 'Todavía no hay cambios registrados.' } = {}) {
  if (!filas.length) return html`<p class="secundario">${vacio}</p>`;
  return html`<ol class="historial">${filas.map(
    (h) => html`<li class="historial-item historial-${h.accion.toLowerCase()} ${h.idUsuario === null ? 'historial-sistema' : ''}">
      <div class="historial-cabecera">
        <strong>${titulo(h)}</strong>
        ${conRegistro
          ? h.idReserva
            ? html` <a href="#/reservas/${h.idReserva}">reserva ${h.idReserva}</a>`
            : html` <span class="secundario">${nombresTabla[h.tabla] ?? h.tabla} ${h.idRegistro}</span>`
          : ''}
      </div>
      <div class="historial-quien">${fechaYHora(h.fechaHora)} · ${quien(h)}</div>
      ${detalle(h, nombres)}
      ${h.motivo ? html`<p class="historial-motivo">${h.motivo}</p>` : ''}
    </li>`,
  )}</ol>`;
}

/** Arma el mapa id → nombre que usa valor(), a partir de una lista. */
export const nombresPorId = (lista, id, texto) => Object.fromEntries(lista.map((x) => [x[id], texto(x)]));
