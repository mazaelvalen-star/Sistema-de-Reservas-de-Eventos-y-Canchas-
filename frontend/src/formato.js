// Fechas, horas y plata, en el formato de Argentina.
//
// La API trabaja con la hora local del complejo y sin zona horaria: "2026-12-05T21:00:00".
// Por eso las fechas se arman y se leen a mano, sin pasar por UTC.

const pesos = new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS', maximumFractionDigits: 0 });
const diasCortos = ['dom', 'lun', 'mar', 'mié', 'jue', 'vie', 'sáb'];
const diasLargos = ['domingo', 'lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado'];
const meses = ['enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto', 'septiembre',
  'octubre', 'noviembre', 'diciembre'];

export const plata = (monto) => pesos.format(Number(monto ?? 0));

const dos = (n) => String(n).padStart(2, '0');

/** "2026-12-05T21:00:00" → Date en hora local. Acepta también "2026-12-05". */
export function leerFecha(texto) {
  if (!texto) return null;
  if (texto instanceof Date) return texto;
  const [fecha, hora = '00:00:00'] = String(texto).replace('Z', '').split('T');
  const [a, m, d] = fecha.split('-').map(Number);
  const [hh, mm, ss] = hora.split(':').map((x) => Number.parseFloat(x) || 0);
  return new Date(a, m - 1, d, hh, mm, Math.floor(ss));
}

/** Date → "2026-12-05" */
export const isoDia = (f) => `${f.getFullYear()}-${dos(f.getMonth() + 1)}-${dos(f.getDate())}`;

/** Date → "21:00" */
export const hora = (f) => `${dos(f.getHours())}:${dos(f.getMinutes())}`;

/** "2026-12-05" y "21:00" → "2026-12-05T21:00:00", como lo espera la API. */
export const aApi = (dia, horaTexto) => `${dia}T${horaTexto.length === 5 ? `${horaTexto}:00` : horaTexto}`;

/** Date → "2026-12-05T21:00:00" */
export const fechaApi = (f) => `${isoDia(f)}T${hora(f)}:00`;

export function sumarDias(f, dias) {
  const r = new Date(f);
  r.setDate(r.getDate() + dias);
  return r;
}

export function inicioDeSemana(f) {
  const r = new Date(f.getFullYear(), f.getMonth(), f.getDate());
  const corrimiento = (r.getDay() + 6) % 7; // la semana arranca el lunes
  return sumarDias(r, -corrimiento);
}

export const mismoDia = (a, b) => a && b && isoDia(a) === isoDia(b);

/** "sáb 12/12" */
export const diaCorto = (f) => `${diasCortos[f.getDay()]} ${f.getDate()}/${f.getMonth() + 1}`;

/** "sábado 12 de diciembre" */
export const diaLargo = (f) => `${diasLargos[f.getDay()]} ${f.getDate()} de ${meses[f.getMonth()]}`;

/** "sáb 12/12, 21:00" */
export const fechaHora = (texto) => {
  const f = leerFecha(texto);
  return f ? `${diaCorto(f)}, ${hora(f)}` : '';
};

/** Inicio y fin de una reserva: "sáb 12/12, de 21:00 a 04:00 (del domingo)" */
export function rango(inicioTexto, finTexto) {
  const i = leerFecha(inicioTexto);
  const f = leerFecha(finTexto);
  if (!i || !f) return '';
  const otroDia = !mismoDia(i, f) ? ` del ${diasLargos[f.getDay()]}` : '';
  return `${diaCorto(i)}, de ${hora(i)} a ${hora(f)}${otroDia}`;
}

/** Fecha sola de la API ("2026-10-16") → "16/10/2026" */
export function fechaCorta(texto) {
  if (!texto) return '';
  const f = leerFecha(texto);
  return `${dos(f.getDate())}/${dos(f.getMonth() + 1)}/${f.getFullYear()}`;
}

export const horasEntre = (inicio, fin) => (leerFecha(fin) - leerFecha(inicio)) / 3_600_000;

/** Fecha y hora completas, para el historial: "01/12/2026 23:07" */
export function fechaYHora(texto) {
  const f = leerFecha(texto);
  return f ? `${dos(f.getDate())}/${dos(f.getMonth() + 1)}/${f.getFullYear()} ${hora(f)}` : '';
}

export const nombreTipo = { Salon: 'Salón', Quincho: 'Quincho', Cantina: 'Cantina', Cancha: 'Cancha' };
export const nombreCondicion = { Afiliado: 'Afiliado', NoAfiliado: 'No afiliado' };
