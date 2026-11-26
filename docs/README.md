# Documentación del proyecto

Documentación técnica del Sistema de Reservas de Eventos y Canchas del Complejo ATEP.

| Documento | Qué tiene |
| --- | --- |
| [requisitos.md](requisitos.md) | Qué hace el sistema: cada requisito con sus reglas de negocio, su lugar en la API y sus pruebas. |
| [supuestos.md](supuestos.md) | Lo que está programado sin confirmar con el complejo, y dónde se cambia cada cosa. |
| [modelo-relacional.md](modelo-relacional.md) | El modelo relacional (DER v7): cada tabla con su clave primaria y sus claves foráneas, cómo sale del DER y la normalización. |
| [diccionario-de-datos.md](diccionario-de-datos.md) | Las 15 tablas de la base, columna por columna. |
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

El diagrama entidad-relación es la versión 7, del 25/11/2026, en dos notaciones:

- [der-chen-v7.png](der-chen-v7.png): como se hace en clase, con entidades (rectángulos), relaciones
  (rombos), atributos (óvalos) y la cardinalidad (mín, máx) de cada lado. Se edita en draw.io con
  [der-chen-v7.drawio](der-chen-v7.drawio).
- [der-v7.png](der-v7.png): pata de gallo, con las tablas y columnas tal como quedan en MySQL.
