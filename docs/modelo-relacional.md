# Modelo relacional

Versión 9, del 01/12/2026. Sale del DER conceptual y es lo que crea
[`database/01_esquema.sql`](../database/01_esquema.sql): 17 tablas. El detalle de cada columna (tipo, si
acepta nulos, restricciones) está en el [diccionario de datos](diccionario-de-datos.md).

**Cómo se lee:** la clave primaria va <ins>subrayada</ins>; las claves foráneas van en *cursiva*, con la
tabla a la que apuntan después de la flecha; `UQ` marca un valor que no se repite.

## Tablas

**Personas**

- CLIENTE (<ins>id_cliente</ins>, dni `UQ`, nombre, apellido, telefono, email, es_afiliado, nro_afiliado,
  activo, fecha_alta, *id_usuario_alta* → USUARIO)
- EMPLEADO (<ins>id_empleado</ins>, dni `UQ`, nombre, apellido, telefono, email, cargo, activo, fecha_alta)
- DOMICILIO (<ins>id_domicilio</ins>, tipo_titular, *id_cliente* → CLIENTE `UQ`, *id_empleado* → EMPLEADO `UQ`,
  calle, numero, piso_depto, barrio, localidad, codigo_postal) · `tipo_titular` es Cliente o Empleado, y
  según cuál sea está cargada una sola de las dos claves foráneas

**Acceso al sistema**

- PERFIL (<ins>id_perfil</ins>, nombre `UQ`, descripcion)
- PERMISO (<ins>id_permiso</ins>, codigo `UQ`, descripcion)
- PERFIL_PERMISO (<ins>*id_perfil* → PERFIL, *id_permiso* → PERMISO</ins>)
- USUARIO (<ins>id_usuario</ins>, *id_empleado* → EMPLEADO `UQ`, *id_perfil* → PERFIL, nombre_usuario `UQ`,
  clave_hash, activo, debe_cambiar_clave, intentos_fallidos, bloqueado_hasta, fecha_alta, ultimo_ingreso)
- RECUPERACION_CLAVE (<ins>id_recuperacion</ins>, *id_usuario* → USUARIO, codigo_hash, fecha_solicitud,
  vence, intentos, usado)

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
  *id_turno_fijo* → TURNO_FIJO (puede ser nula), fecha_hora_inicio, fecha_hora_fin, lleva_decoracion,
  ingreso_decoracion, tipo_evento, cantidad_invitados, cantidad_mesas, sillas_por_mesa, detalle_armado,
  monto_total, evento_oficial, estado, fecha_registro) · `UQ` (id_turno_fijo, fecha_hora_inicio)
- RESERVA_ESPACIO (<ins>id_reserva_espacio</ins>, *id_reserva* → RESERVA, *id_espacio* → ESPACIO) ·
  `UQ` (id_reserva, id_espacio)
- PAGO (<ins>id_pago</ins>, *id_reserva* → RESERVA, *id_usuario_registro* → USUARIO, nro_ticket `UQ`, fecha,
  concepto)
- DETALLE_PAGO (<ins>id_detalle_pago</ins>, *id_pago* → PAGO, *id_tipo_pago* → TIPO_PAGO, monto)

**Historial de cambios**

- HISTORIAL_CAMBIO (<ins>id_historial</ins>, fecha_hora, *id_usuario* → USUARIO (nula si lo hizo el sistema),
  tabla, id_registro, *id_reserva* → RESERVA (nula si el cambio no es de una reserva), accion, detalle,
  motivo)

## Del DER conceptual a las tablas

La regla es siempre la misma: en una relación 1:N, la clave foránea va en la tabla del lado N; en una 1:1,
va en uno de los dos lados y con `UNIQUE`; una N:M se convierte en una tabla intermedia.

| Relación del DER | Tipo | Cómo queda en las tablas |
| --- | --- | --- |
| DOMICILIO es de CLIENTE | 1:1 | `domicilio.id_cliente`, con `UNIQUE`, y `tipo_titular` = Cliente |
| DOMICILIO es de EMPLEADO | 1:1 | `domicilio.id_empleado`, con `UNIQUE`, y `tipo_titular` = Empleado |
| EMPLEADO posee USUARIO | 1:1 | `usuario.id_empleado`, obligatoria y con `UNIQUE`: todo usuario es de un empleado, y un empleado tiene como mucho un usuario (S8) |
| USUARIO tiene PERFIL | N:1 | `usuario.id_perfil`: un solo perfil por usuario (S8) |
| PERFIL otorga PERMISO | N:M | Tabla PERFIL_PERMISO, con clave primaria compuesta |
| USUARIO da de alta CLIENTE | 1:N | `cliente.id_usuario_alta`: el usuario responsable del alta |
| USUARIO pide RECUPERACION_CLAVE | 1:N | `recuperacion_clave.id_usuario` |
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
| USUARIO hace HISTORIAL_CAMBIO | 1:N | `historial_cambio.id_usuario`, que puede quedar nula: lo que el sistema hace solo (vencer una reserva, renovar un turno fijo) no tiene usuario (0,1) |
| RESERVA tiene HISTORIAL_CAMBIO | 1:N | `historial_cambio.id_reserva`, que puede quedar nula: un cambio de un cliente o de una tarifa no es de una reserva (0,1) |

**La fila que cambió.** `historial_cambio` dice qué fila cambió con dos columnas: `tabla` (por ejemplo,
«pago») e `id_registro` (su clave primaria). No es una clave foránea, porque una clave foránea apunta a una
sola tabla y el historial tiene que poder hablar de cualquiera. `id_reserva`, en cambio, sí es clave foránea:
junta en un lugar todo lo que le pasó a una reserva, a sus espacios y a sus pagos.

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
oficial vale cero (RN24). Con el historial de TARIFA se puede saber qué precio regía en cada momento (RN27).
La seña mínima de una reserva no se guarda: sale de la `senia_minima` de sus espacios (RN15, C19).

Hay tres casos que conviene explicar, porque a primera vista parecen romper alguna forma normal:

- **`domicilio.tipo_titular`** se podría deducir de cuál de las dos claves foráneas está cargada. Se guarda
  porque lo pidió la cátedra: deja leer de quién es el domicilio sin mirar las dos columnas. La restricción
  `ck_domicilio_titular` impide que el enumerado y las claves se contradigan.
- **`reserva.lleva_decoracion`** también se podría deducir: es TRUE cuando hay `ingreso_decoracion`. Se
  guarda porque la cátedra pidió que la decoración sea un sí o no, y `ck_reserva_lleva_decoracion` hace que
  las dos columnas digan siempre lo mismo.
- **`historial_cambio.detalle`** es una lista (en JSON) de los campos que cambiaron, con su valor de antes y
  de después. En sentido estricto no es un valor atómico: la forma normalizada sería otra tabla,
  HISTORIAL_DETALLE (id_historial, campo, valor_antes, valor_despues). Se eligió JSON porque cada fila del
  historial se escribe una sola vez, se lee entera y nunca se modifica, y porque los valores son de tipos
  distintos (fechas, montos, textos). MySQL controla que el contenido sea JSON válido.

## Qué cambió respecto de la v8

Las correcciones de la cátedra en la presentación del 01/12/2026:

- CLIENTE suma `activo` (booleano), `fecha_alta` e `id_usuario_alta`, el usuario responsable del alta. Un
  cliente ya no se borra: se da de baja, y a uno dado de baja no se le registran reservas (RN11).
- EMPLEADO suma `fecha_alta` y `email`, adonde llega el código para recuperar la clave (RN29).
- DOMICILIO dice de quién es: un campo enumerado (`tipo_titular`, Cliente o Empleado) y el id de esa
  persona. La clave foránea pasó de la persona al domicilio: ni CLIENTE ni EMPLEADO tienen `id_domicilio`.
- RESERVA: el armado se elige de listas, con `cantidad_mesas` (hasta 50, C20) y `sillas_por_mesa` (hasta 12,
  RN28); `detalle_armado` queda para lo que no entra en las listas. La decoración es un sí o no,
  `lleva_decoracion` (RN17).
- USUARIO suma `debe_cambiar_clave`, `intentos_fallidos` y `bloqueado_hasta`: la clave temporal que pone el
  administrador se cambia al entrar (RN29), y 5 claves incorrectas seguidas bloquean 15 minutos (RN30).
- Tablas nuevas: HISTORIAL_CAMBIO (RN31) y RECUPERACION_CLAVE (RN29).
- TARIFA guarda fecha y hora (`DATETIME(3)`) en `fecha_desde` y `fecha_hasta`: ningún precio se pisa ni se
  borra, aunque cambie dos veces el mismo día.
- PAGO: `nro_ticket` no se repite (RN32), y un pago registrado no se puede modificar ni borrar (triggers).
- Validación de números y caracteres: los teléfonos, el DNI, el ticket, los nombres, el email, el número de
  puerta y el código postal tienen una restricción `CHECK` con su formato (RNF09). Los teléfonos pasan a
  `VARCHAR(15)`: solo números, con la característica.

## Qué cambió de la v7 a la v8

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

- [der-v9.png](der-v9.png): el DER lógico v9 en notación pata de gallo, con las 17 tablas, sus claves y sus
  relaciones. Lo agregado o cambiado en la v9 lleva la marca `v9`. [der-v9.svg](der-v9.svg) es el mismo
  dibujo en vectores: se abre con el navegador y se puede ampliar sin que se pixele.
- [der-chen-v9.png](der-chen-v9.png): el DER conceptual de la v9, con rectángulos, rombos y óvalos. Lo
  agregado en la v9 lleva la marca `v9`. [der-chen-v9.drawio](der-chen-v9.drawio) es el mismo diagrama
  para abrir y editar en [draw.io](https://app.diagrams.net).
- [der-chen-v8.png](der-chen-v8.png) y [der-chen-v8.drawio](der-chen-v8.drawio): el conceptual de la v8,
  para comparar.
- [der-v8.png](der-v8.png): el DER lógico de la v8, para comparar.
- Para ver el diagrama en MySQL Workbench: crear la base con `01_esquema.sql` y usar
  *Database > Reverse Engineer*.
