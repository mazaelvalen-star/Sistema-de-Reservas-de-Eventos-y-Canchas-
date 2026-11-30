# Modelo relacional

Versión 8, del 29/11/2026. Sale del DER conceptual ([der-chen-v8.png](der-chen-v8.png)) y es lo que crea
[`database/01_esquema.sql`](../database/01_esquema.sql): 15 tablas. El detalle de cada columna (tipo, si
acepta nulos, restricciones) está en el [diccionario de datos](diccionario-de-datos.md).

**Cómo se lee:** la clave primaria va <ins>subrayada</ins>; las claves foráneas van en *cursiva*, con la
tabla a la que apuntan después de la flecha; `UQ` marca un valor que no se repite.

## Tablas

**Personas**

- DOMICILIO (<ins>id_domicilio</ins>, calle, numero, piso_depto, barrio, localidad, codigo_postal)
- CLIENTE (<ins>id_cliente</ins>, *id_domicilio* → DOMICILIO `UQ`, dni `UQ`, nombre, apellido, telefono,
  email, es_afiliado, nro_afiliado)
- EMPLEADO (<ins>id_empleado</ins>, *id_domicilio* → DOMICILIO `UQ`, dni `UQ`, nombre, apellido, telefono,
  cargo, activo)

**Acceso al sistema**

- PERFIL (<ins>id_perfil</ins>, nombre `UQ`, descripcion)
- PERMISO (<ins>id_permiso</ins>, codigo `UQ`, descripcion)
- PERFIL_PERMISO (<ins>*id_perfil* → PERFIL, *id_permiso* → PERMISO</ins>)
- USUARIO (<ins>id_usuario</ins>, *id_empleado* → EMPLEADO `UQ`, *id_perfil* → PERFIL, nombre_usuario `UQ`,
  clave_hash, activo, fecha_alta, ultimo_ingreso)

**Espacios y precios**

- ESPACIO (<ins>id_espacio</ins>, nombre `UQ`, tipo, descripcion, capacidad, habilitado, senia_minima)
- TARIFA (<ins>id_tarifa</ins>, *id_espacio* → ESPACIO, *id_usuario_registro* → USUARIO, condicion, monto,
  fecha_desde, fecha_hasta) · `UQ` (id_espacio, condicion, fecha_desde) y, como mucho, una tarifa vigente
  (fecha_hasta nula) por espacio y condición
- TIPO_PAGO (<ins>id_tipo_pago</ins>, nombre `UQ`, activo)

**Reservas y pagos**

- TURNO_FIJO (<ins>id_turno_fijo</ins>, *id_cliente* → CLIENTE, *id_espacio* → ESPACIO,
  *id_usuario_registro* → USUARIO, primer_inicio, primer_fin, fecha_baja, fecha_registro)
- RESERVA (<ins>id_reserva</ins>, *id_cliente* → CLIENTE (nula en un evento oficial), *id_usuario_registro* → USUARIO,
  *id_turno_fijo* → TURNO_FIJO (puede ser nula), fecha_hora_inicio, fecha_hora_fin, ingreso_decoracion,
  tipo_evento, cantidad_invitados, detalle_armado, monto_total, evento_oficial, estado, fecha_registro) ·
  `UQ` (id_turno_fijo, fecha_hora_inicio)
- RESERVA_ESPACIO (<ins>id_reserva_espacio</ins>, *id_reserva* → RESERVA, *id_espacio* → ESPACIO) ·
  `UQ` (id_reserva, id_espacio)
- PAGO (<ins>id_pago</ins>, *id_reserva* → RESERVA, *id_usuario_registro* → USUARIO, nro_ticket, fecha,
  concepto)
- DETALLE_PAGO (<ins>id_detalle_pago</ins>, *id_pago* → PAGO, *id_tipo_pago* → TIPO_PAGO, monto)

## Del DER conceptual a las tablas

La regla es siempre la misma: en una relación 1:N, la clave foránea va en la tabla del lado N; en una 1:1,
va en uno de los dos lados y con `UNIQUE`; una N:M se convierte en una tabla intermedia.

| Relación del DER | Tipo | Cómo queda en las tablas |
| --- | --- | --- |
| CLIENTE vive en DOMICILIO | 1:1 | `cliente.id_domicilio`, con `UNIQUE` |
| EMPLEADO vive en DOMICILIO | 1:1 | `empleado.id_domicilio`, con `UNIQUE` |
| EMPLEADO posee USUARIO | 1:1 | `usuario.id_empleado`, obligatoria y con `UNIQUE`: todo usuario es de un empleado, y un empleado tiene como mucho un usuario (S8) |
| USUARIO tiene PERFIL | N:1 | `usuario.id_perfil`: un solo perfil por usuario (S8) |
| PERFIL otorga PERMISO | N:M | Tabla PERFIL_PERMISO, con clave primaria compuesta |
| CLIENTE pacta TURNO_FIJO | 1:N | `turno_fijo.id_cliente` |
| CLIENTE realiza RESERVA | 1:N | `reserva.id_cliente`, que puede quedar nula: un evento oficial del gremio no tiene cliente (0,1) (RN24) |
| TURNO_FIJO genera RESERVA | 1:N | `reserva.id_turno_fijo`, que puede quedar nula: la mayoría de las reservas no son de un turno fijo (0,1) |
| TURNO_FIJO se juega en ESPACIO | N:1 | `turno_fijo.id_espacio` |
| RESERVA incluye ESPACIO | N:M | Tabla RESERVA_ESPACIO |
| ESPACIO se cobra con TARIFA | 1:N | `tarifa.id_espacio` |
| USUARIO registra TARIFA, TURNO_FIJO, RESERVA y PAGO | 1:N | `id_usuario_registro` en cada una de esas tablas |
| RESERVA se paga con PAGO | 1:N | `pago.id_reserva` |
| PAGO se compone de DETALLE_PAGO | 1:N | `detalle_pago.id_pago` |
| TIPO_PAGO clasifica DETALLE_PAGO | 1:N | `detalle_pago.id_tipo_pago` |

## Normalización

Las tablas están en tercera forma normal:

- **1FN.** No hay grupos que se repitan dentro de una fila: los espacios de una reserva van en
  RESERVA_ESPACIO, los medios con que se paga van en DETALLE_PAGO y los permisos de un perfil, en
  PERFIL_PERMISO.
- **2FN.** La única clave compuesta es la de PERFIL_PERMISO, y esa tabla no tiene otras columnas.
- **3FN.** Ninguna columna depende de otra que no sea la clave. Por ejemplo, la reserva no copia si el
  cliente es afiliado (sale de CLIENTE), y el total de un pago no se guarda, porque es la suma de sus
  detalles.

`reserva.monto_total` se guarda a propósito, aunque se calcule con TARIFA: es el importe de esa reserva.
Sigue al precio vigente mientras no esté pagada del todo (RN21), pero después queda fijo, y un evento
oficial vale cero (RN24). Con el historial de TARIFA se puede saber qué precio regía cada día (RN27). La
seña mínima de una reserva no se guarda: sale de la `senia_minima` de sus espacios (RN15, C19).

## Qué cambió respecto de la v7

Las respuestas del complejo del 29/11/2026:

- ESPACIO suma `senia_minima`: la seña mínima depende del valor del espacio (RN15). Las canchas no tienen,
  porque no llevan seña (RN20).
- RESERVA: `sin_cargo` pasa a `evento_oficial`, y `id_cliente` puede quedar nula. Las actividades del
  gremio se anotan como evento oficial, no a nombre de una persona (RN24). Por eso, en el DER, una
  RESERVA es de (0,1) CLIENTE.

## Qué cambió de la v6 a la v7

- Vuelven EMPLEADO, USUARIO, PERFIL y PERMISO: la cátedra pidió que cada persona que usa el sistema entre
  con su usuario y su clave (RN25).
- PERFIL_PERMISO reemplaza al «perfil mínimo» que tenía PERMISO en la v4: cada perfil tiene los permisos
  que se le asignan, sin depender de una jerarquía.
- La clave foránea entre EMPLEADO y USUARIO pasó a USUARIO (en la v4 estaba en EMPLEADO). Así no puede
  existir un usuario que no sea de un empleado.
- TARIFA, TURNO_FIJO, RESERVA y PAGO guardan qué usuario las registró (`id_usuario_registro`).
- TARIFA guarda desde y hasta cuándo valió cada precio, en lugar de pisarlo (RN27).
- CLIENTE no tiene usuario: los clientes no usan el sistema, porque no hay sitio web.

## Archivos

- [der-chen-v8.png](der-chen-v8.png): el DER conceptual, con rectángulos, rombos y óvalos.
  [der-chen-v8.drawio](der-chen-v8.drawio) es el mismo diagrama para abrir y editar en
  [draw.io](https://app.diagrams.net).
- [der-v8.png](der-v8.png): el DER lógico en notación pata de gallo, con las tablas y sus claves.
- Para ver el diagrama en MySQL Workbench: crear la base con `01_esquema.sql` y usar
  *Database > Reverse Engineer*.
