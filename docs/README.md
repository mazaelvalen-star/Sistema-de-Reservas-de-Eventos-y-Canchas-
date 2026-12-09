# Documentación del proyecto

Documentación técnica del Sistema de Reservas de Eventos y Canchas del Complejo ATEP.

| Documento | Qué tiene |
| --- | --- |
| [requisitos.md](requisitos.md) | Qué hace el sistema: cada requisito con sus reglas de negocio, su lugar en la API y sus pruebas. |
| [supuestos.md](supuestos.md) | Lo que está programado sin confirmar con el complejo, y dónde se cambia cada cosa. |
| [modelo-relacional.md](modelo-relacional.md) | El modelo relacional (DER v9): cada tabla con su clave primaria y sus claves foráneas, cómo sale del DER y la normalización. |
| [diccionario-de-datos.md](diccionario-de-datos.md) | Las 17 tablas de la base, columna por columna, con sus restricciones y sus triggers. |
| [bitacora.md](bitacora.md) | Qué se hizo y qué se decidió en cada sprint. |

En el resto del repositorio:

| Dónde | Qué tiene |
| --- | --- |
| [`README.md`](../README.md) | El proyecto: descripción, justificación, objetivos, alcance y cronograma. |
| [`database/README.md`](../database/README.md) | Cómo crear la base y qué controla sola. |
| [`src/README.md`](../src/README.md) | Cómo levantar la API, cómo está armada y cómo sumarle un módulo. |
| [`tests/README.md`](../tests/README.md) | Las pruebas: cómo correrlas y qué verifica cada caso. |

El relevamiento (la entrevista, el acta y las reglas de negocio con su fuente) es un documento
interno del equipo, porque nombra a personas del complejo. Se entrega en PDF.

El diagrama entidad-relación es la versión 9, del 01/12/2026, con las correcciones de la cátedra:

- [der-v9.png](der-v9.png): pata de gallo, con las tablas y columnas tal como quedan en MySQL. Lo
  agregado o cambiado en la v9 lleva la marca `v9`. [der-v9.svg](der-v9.svg) es el mismo dibujo en
  vectores.
- [der-chen-v9.png](der-chen-v9.png): el conceptual de la v9, como se hace en clase, con entidades
  (rectángulos), relaciones (rombos), atributos (óvalos) y la cardinalidad (mín, máx) de cada lado. Lo
  agregado en la v9 lleva la marca `v9`. Se edita en draw.io con [der-chen-v9.drawio](der-chen-v9.drawio).
- [der-chen-v8.png](der-chen-v8.png) y [der-chen-v8.drawio](der-chen-v8.drawio): el conceptual de la v8,
  para comparar.
- [der-v8.png](der-v8.png): el de pata de gallo de la v8, para comparar.

Las imágenes de los documentos de la entrega están en [manual](manual) (las capturas del Manual de
usuario, con el número de figura en el nombre) y en [carpeta](carpeta) (la arquitectura y el
diagrama de Gantt de la Carpeta del TFI).
