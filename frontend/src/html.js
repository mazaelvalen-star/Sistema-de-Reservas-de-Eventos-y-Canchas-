// Armado de HTML con plantillas de texto, sin frameworks.
//
// html`<p>${cliente.nombre}</p>` escapa todo lo que se interpola: si un nombre trae
// "<script>", se muestra como texto y no se ejecuta. Lo que ya es HTML armado con html``
// (por ejemplo, una lista de filas) se inserta tal cual.

class Html {
  constructor(texto) {
    this.texto = texto;
  }
  toString() {
    return this.texto;
  }
}

const reemplazos = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };

export function esc(valor) {
  return String(valor).replace(/[&<>"']/g, (c) => reemplazos[c]);
}

function aTexto(valor) {
  if (valor === null || valor === undefined || valor === false) return '';
  if (valor instanceof Html) return valor.texto;
  if (Array.isArray(valor)) return valor.map(aTexto).join('');
  return esc(valor);
}

export function html(partes, ...valores) {
  let texto = partes[0];
  valores.forEach((valor, i) => {
    texto += aTexto(valor) + partes[i + 1];
  });
  return new Html(texto);
}

/** Para un texto que ya es HTML seguro (no viene de los datos). */
export const crudo = (texto) => new Html(texto);
