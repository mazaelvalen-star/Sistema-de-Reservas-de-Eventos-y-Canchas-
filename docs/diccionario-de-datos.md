# Diccionario de datos

Describe las 17 tablas de la base `atep_reservas`, que implementa el DER v9 (el modelo relacional está en
[modelo-relacional.md](modelo-relacional.md)). La estructura sale de
`database/01_esquema.sql`; si se cambia una tabla ahí, hay que actualizar también esta página.

Cómo leer las tablas:

- **Obligatorio:** «Sí» significa que la columna no acepta valores vacíos (`NOT NULL`).
- **Clave:** PK es la clave primaria, FK una clave foránea (con la tabla a la que apunta) y UQ un valor que no se repite.
- Los códigos RN son reglas de negocio, los S son supuestos del modelo y los C, supuestos del código. Los que
  siguen sin confirmar están en [supuestos.md](supuestos.md).

Todas las claves primarias son números que MySQL asigna automáticamente (`AUTO_INCREMENT`), y los importes son
`DECIMAL(12,2)`, que guarda los centavos sin errores de redondeo. Lo que es sí o no se declara `BOOLEAN`.

**Los sí/no (09/12/2026).** MySQL no tiene un tipo booleano propio: `BOOLEAN` es otro nombre de `TINYINT(1)`,
y por eso Workbench y `DESCRIBE` muestran `tinyint(1)` en estas columnas. Por dentro es un número que va de
-128 a 127, así que sin otro control la base aceptaría, por ejemplo, un cliente con `activo` = 2. Por eso cada
sí/no lleva una restricción `CHECK` que solo deja 0 (FALSE) o 1 (TRUE). Se llaman `ck_<tabla>_<columna>_bool`.
Los `TINYINT UNSIGNED` que quedan (`intentos_fallidos`, `intentos`, `cantidad_mesas` y `sillas_por_mesa`) no
son sí/no: son cantidades.

**Validación de números y caracteres (RNF09, 01/12/2026).** Los datos que son solo números (DNI, teléfono,
número de ticket) y los que son solo letras (nombre y apellido) se controlan en tres lugares: la pantalla no
deja escribir lo que no va, la API rechaza el dato con un mensaje para cada campo, y la base tiene una
restricción `CHECK` con la misma expresión regular, por si alguien carga datos sin pasar por la API. Se
guardan como texto (`VARCHAR`), no como número, porque son identificadores: no se hacen cuentas con ellos y un
cero adelante importa.

## espacio

Lo que el complejo alquila: el salón, los quinchos, la cantina y las canchas.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_espacio` | INT | Sí | PK | Identificador del espacio. |
| `nombre` | VARCHAR(60) | Sí | UQ | Nombre con el que se lo conoce, por ejemplo «Quincho 1». No se repite. |
| `tipo` | VARCHAR(20) | Sí | — | Salon, Quincho, Cantina o Cancha. Las canchas se cobran por hora y no llevan seña (RN07, RN20). |
| `descripcion` | VARCHAR(300) | No | — | Servicios incluidos en el alquiler. |
| `capacidad` | INT | Sí | — | Cantidad máxima de personas (RN03). |
| `habilitado` | BOOLEAN | Sí | — | FALSE = dado de baja: no se puede reservar, pero conserva su historial. Por defecto, TRUE. |
| `senia_minima` | DECIMAL(12,2) | No | — | Lo mínimo que hay que dejar de seña para reservarlo: depende del valor del espacio (RN15). Vacío en las canchas, que no llevan seña (RN20). Si una reserva junta varios espacios, se suman (C19). |

Además:

- `ck_espacio_capacidad`: la capacidad es mayor a cero.
- `ck_espacio_senia`: las canchas no tienen seña mínima, y los demás espacios la tienen y es mayor a cero (RN15, RN20).
- `ck_espacio_tipo`: el tipo es Salon, Quincho, Cantina o Cancha.
- `ck_espacio_habilitado_bool`: `habilitado` solo vale 0 o 1.

## tarifa

El precio de cada espacio para afiliados y para no afiliados, con su historial (RN27). El precio no cambia por
día ni por horario (S3, confirmado): en cada momento hay uno solo por espacio y condición, el vigente. Cuando
cambia, la fila vigente se cierra (`fecha_hasta` = el momento del cambio) y se agrega otra con el precio
nuevo, que vale desde ese mismo momento. Ninguna fila se pisa ni se borra, aunque el precio cambie dos veces
el mismo día, y «quitar» una tarifa también es cerrarla: así queda registrado cuánto valía cada cosa, desde
qué hora y quién lo cargó (corrección del 01/12/2026). El motivo de cada cambio queda en `historial_cambio`.
Las reservas que todavía no están pagadas del todo pasan al precio nuevo (RN21), y ese cambio de su total
también queda en el historial de cada reserva.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_tarifa` | INT | Sí | PK | Identificador de la tarifa. |
| `id_espacio` | INT | Sí | FK → espacio, UQ compuesta | Espacio al que corresponde el precio. |
| `id_usuario_registro` | INT | Sí | FK → usuario | Quién cargó el precio (RN25). |
| `condicion` | VARCHAR(20) | Sí | UQ compuesta | Afiliado o NoAfiliado. |
| `monto` | DECIMAL(12,2) | Sí | — | Precio del espacio para esa condición, en pesos: por evento, o por hora en las canchas (RN07). |
| `fecha_desde` | DATETIME(3) | Sí | UQ compuesta | Desde qué momento vale el precio: fecha y hora, con milésimas de segundo. |
| `fecha_hasta` | DATETIME(3) | No | — | Hasta qué momento valió: el mismo instante en que empezó el precio siguiente. Vacío = es el precio vigente. |
| `vigente` | BOOLEAN | — | UQ compuesta | Columna calculada por MySQL: TRUE si `fecha_hasta` está vacía, NULL si no. No se carga: existe para el UNIQUE de abajo. |

Además:

- `uq_tarifa_vigente`: a lo sumo una tarifa vigente por espacio y condición (RN27). Las filas con `vigente` en
  NULL, las del historial, no chocan entre sí.
- `uq_tarifa_desde`: un espacio no tiene dos precios que empiecen en el mismo instante para la misma
  condición. Como se guarda la hora, dos cambios del mismo día son dos filas distintas.
- `ck_tarifa_condicion`: la condición es Afiliado o NoAfiliado.
- `ck_tarifa_monto`: el monto es mayor a cero.
- `ck_tarifa_vigencia`: `fecha_hasta` no es anterior a `fecha_desde`.

## cliente

La persona que reserva. No usa el sistema: sus datos los carga la administración. No se borra: se da de
baja (RN11), porque sus reservas y sus pagos siguen a su nombre.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_cliente` | INT | Sí | PK | Identificador del cliente. |
| `dni` | VARCHAR(10) | Sí | UQ | 7 u 8 números, sin puntos. No se repite. |
| `nombre` | VARCHAR(60) | Sí | — | Nombre. Solo letras, espacios, apóstrofo, punto y guion. |
| `apellido` | VARCHAR(60) | Sí | — | Apellido, con las mismas reglas que el nombre. |
| `telefono` | VARCHAR(15) | Sí | — | Teléfono de contacto: de 7 a 15 números, con la característica y sin guiones ni espacios. |
| `email` | VARCHAR(120) | No | — | Correo electrónico. |
| `es_afiliado` | BOOLEAN | Sí | — | TRUE = afiliado a ATEP: paga la tarifa de afiliado (RN07). Por defecto, FALSE. |
| `nro_afiliado` | VARCHAR(20) | No | — | Número de afiliado: letras y números, con / o - entre medio. Obligatorio si es afiliado (RN08). |
| `activo` | BOOLEAN | Sí | — | FALSE = dado de baja: no se le pueden registrar reservas ni turnos fijos (RN11). Por defecto, TRUE. |
| `fecha_alta` | DATETIME | Sí | — | Cuándo se lo registró. Por defecto, el momento en que se guarda. |
| `id_usuario_alta` | INT | Sí | FK → usuario | El usuario responsable del alta (RN25). |

Además:

- `ck_cliente_afiliado`: un afiliado tiene que tener número de afiliado (RN08).
- `ck_cliente_dni`: el DNI tiene 7 u 8 números.
- `ck_cliente_telefono`: el teléfono tiene de 7 a 15 números y nada más.
- `ck_cliente_nombre`: el nombre y el apellido empiezan con una letra y solo tienen letras (con tilde o ñ),
  espacios, apóstrofo, punto o guion.
- `ck_cliente_email`: si hay email, tiene la forma `algo@algo.algo`.
- `ck_cliente_nro_afiliado`: el número de afiliado tiene letras y números, separados como mucho por / o -.
- `ck_cliente_es_afiliado_bool` y `ck_cliente_activo_bool`: `es_afiliado` y `activo` solo valen 0 o 1.
- Los triggers `trg_reserva_cliente_activo` y `trg_turno_fijo_cliente_activo` no dejan registrar una reserva
  ni un turno fijo a nombre de un cliente dado de baja (RN11). Ver [Triggers](#triggers).

## domicilio

La dirección de un cliente o de un empleado. Cada domicilio es de una sola persona (S6), y desde el
01/12/2026 dice de quién es: un campo enumerado con el tipo de titular (Cliente o Empleado) y el id de esa
persona. La clave foránea pasó de la persona al domicilio.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_domicilio` | INT | Sí | PK | Identificador del domicilio. |
| `tipo_titular` | ENUM('Cliente', 'Empleado') | Sí | — | De qué tipo de persona es el domicilio. MySQL no acepta otro valor. |
| `id_cliente` | INT | No | FK → cliente, UQ | El cliente, si `tipo_titular` es Cliente. Un cliente tiene un solo domicilio. |
| `id_empleado` | INT | No | FK → empleado, UQ | El empleado, si `tipo_titular` es Empleado. Un empleado tiene un solo domicilio. |
| `calle` | VARCHAR(80) | Sí | — | Calle. |
| `numero` | VARCHAR(10) | Sí | — | Número de puerta: hasta 6 números, con « bis» si corresponde, o «S/N». Es texto por eso. |
| `piso_depto` | VARCHAR(20) | No | — | Piso y departamento. |
| `barrio` | VARCHAR(60) | No | — | Barrio. |
| `localidad` | VARCHAR(60) | Sí | — | Localidad. |
| `codigo_postal` | VARCHAR(10) | No | — | Código postal: 4 números (4000) o el formato nuevo de 8 caracteres (T4000ABC). |

Además:

- `ck_domicilio_titular`: según `tipo_titular`, está cargado `id_cliente` o `id_empleado`, nunca los dos ni
  ninguno. Así el enumerado y las claves no se pueden contradecir.
- `ck_domicilio_numero` y `ck_domicilio_cp`: el número de puerta y el código postal tienen la forma de arriba.
- `uq_domicilio_cliente` y `uq_domicilio_empleado`: una persona no tiene dos domicilios. MySQL deja repetir
  NULL en un UNIQUE, así que muchos domicilios pueden tener vacío `id_cliente` (los de los empleados).

## reserva

El centro del modelo: une al cliente con los espacios, el horario y los pagos.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_reserva` | INT | Sí | PK | Identificador de la reserva. |
| `id_cliente` | INT | No | FK → cliente | Titular de la reserva. Vacío solo en un evento oficial del gremio, que no va a nombre de una persona (RN24). |
| `id_usuario_registro` | INT | Sí | FK → usuario | Quién la registró en el sistema (RN25). No es el titular: es el empleado que la cargó. |
| `id_turno_fijo` | INT | No | FK → turno_fijo, UQ compuesta | Si es la semana de un turno fijo, cuál (RN22). Vacío en las demás reservas. |
| `fecha_hora_inicio` | DATETIME | Sí | UQ compuesta | Cuándo empieza el evento. |
| `fecha_hora_fin` | DATETIME | Sí | — | Cuándo termina. Puede ser del día siguiente: los eventos terminan a las 4:00. |
| `lleva_decoracion` | BOOLEAN | Sí | — | TRUE = ingresan antes del evento a decorar (RN17). Por defecto, FALSE. |
| `ingreso_decoracion` | DATETIME | No | — | Desde cuándo pueden entrar a decorar: obligatorio si `lleva_decoracion` es TRUE, y vacío si es FALSE. El espacio queda ocupado desde esa hora (RN17). |
| `tipo_evento` | VARCHAR(60) | No | — | Cumpleaños, casamiento, partido... En un evento oficial es el nombre de la actividad, y es obligatorio (RN24). |
| `cantidad_invitados` | INT | No | — | Invitados que informa el cliente (RN16). No puede superar la capacidad (RN03). |
| `cantidad_mesas` | TINYINT UNSIGNED | No | — | Cuántas mesas: se elige de una lista, de 1 a 50 (RN16, C20). |
| `sillas_por_mesa` | TINYINT UNSIGNED | No | — | Cuántas sillas en cada mesa: se elige de una lista, de 1 a 12 (RN28). Va junto con `cantidad_mesas`: o están las dos o ninguna. |
| `detalle_armado` | VARCHAR(500) | No | — | Lo que no entra en las listas: mesa dulce, tablón para el pernil, escenario (RN16). |
| `monto_total` | DECIMAL(12,2) | Sí | — | Suma de las tarifas de sus espacios: las canchas por hora y los demás por evento (RN07). Sigue la tarifa vigente hasta que la reserva se paga del todo (RN21). |
| `evento_oficial` | BOOLEAN | Sí | — | TRUE = actividad del gremio, anotada como evento oficial: no tiene cliente, no se cobra, no lleva seña y queda confirmada (RN24). Por defecto, FALSE. |
| `estado` | VARCHAR(20) | Sí | — | Pendiente, Confirmada, Cancelada o Vencida (RN05 y RN10). Solo una confirmada ocupa el espacio: una pendiente espera la seña (RN06), y una reserva solo de canchas, o un evento oficial, nace confirmada (RN20, RN24). Por defecto, Pendiente. |
| `fecha_registro` | DATETIME | Sí | — | Cuándo se cargó. Desde acá se cuentan las horas para dejar la seña antes de que la reserva venza (C12). Por defecto, el momento en que se guarda. |

Además:

- `ck_reserva_decoracion`: el ingreso para decorar no es posterior al inicio.
- `ck_reserva_lleva_decoracion`: si lleva decoración tiene la hora de ingreso, y si no lleva, no la tiene (RN17).
- `ck_reserva_mesas` y `ck_reserva_sillas`: de 1 a 50 mesas (C20) y de 1 a 12 sillas por mesa (RN28).
- `ck_reserva_armado`: la cantidad de mesas y las sillas por mesa se cargan juntas o no se carga ninguna.
- `ck_reserva_estado`: el estado es Pendiente, Confirmada, Cancelada o Vencida.
- `ck_reserva_horario`: el fin es posterior al inicio.
- `ck_reserva_invitados`: si se informan invitados, son más de cero.
- `ck_reserva_monto`: el monto no es negativo.
- `ck_reserva_evento_oficial`: un evento oficial no tiene cliente, tiene monto 0 y lleva el nombre de la actividad; cualquier otra reserva tiene cliente (RN24).
- `ck_reserva_lleva_decoracion_bool` y `ck_reserva_evento_oficial_bool`: `lleva_decoracion` y `evento_oficial` solo valen 0 o 1.
- `uq_reserva_turno_semana`: un turno fijo tiene una sola reserva por semana (id_turno_fijo y fecha_hora_inicio no se repiten).
- `trg_reserva_cliente_activo`: no se registra una reserva a nombre de un cliente dado de baja (RN11).
- Cada alta y cada cambio (de horario, de precio, de estado, de espacios, de pagos) queda en `historial_cambio`
  con la reserva, el usuario y la hora (RN31).

## turno_fijo

RN22: un cliente que juega en la misma cancha, el mismo día y en el mismo horario todas las semanas,
hasta que deja de venir. Cada semana es una fila de `reserva` que apunta al turno: se paga cuando juegan
y, si una semana no van, se cancela esa reserva.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_turno_fijo` | INT | Sí | PK | Identificador del turno. |
| `id_cliente` | INT | Sí | FK → cliente | Quién juega. Paga la tarifa de su condición (RN07, RN08). |
| `id_espacio` | INT | Sí | FK → espacio | La cancha. La API controla que sea una cancha. |
| `id_usuario_registro` | INT | Sí | FK → usuario | Quién lo registró (RN25). Las semanas que el sistema renueva solo quedan a su nombre. |
| `primer_inicio` | DATETIME | Sí | — | Cuándo empieza el primer turno. Se repite cada 7 días: el día de la semana y la hora salen de acá. |
| `primer_fin` | DATETIME | Sí | — | Cuándo termina el primer turno. Siempre horas enteras (RN23). |
| `fecha_baja` | DATE | No | — | Cuando dejan de venir. Vacío = el turno sigue. |
| `fecha_registro` | DATETIME | Sí | — | Cuándo se cargó. Por defecto, el momento en que se guarda. |

Además:

- `ck_turno_fijo_horario`: el fin es posterior al inicio.
- `ck_turno_fijo_horas`: dura horas enteras (RN23).
- `trg_turno_fijo_cliente_activo`: no se registra un turno fijo a nombre de un cliente dado de baja (RN11).

## reserva_espacio

Los espacios que incluye cada reserva. Resuelve la relación de muchos a muchos entre RESERVA y ESPACIO.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_reserva_espacio` | INT | Sí | PK | Identificador del renglón. |
| `id_reserva` | INT | Sí | FK → reserva, UQ compuesta | Reserva a la que pertenece. |
| `id_espacio` | INT | Sí | FK → espacio, UQ compuesta | Espacio incluido en la reserva. |

Además:

- `fk_re_reserva`: si se borra la fila de `reserva`, se borran también sus filas de esta tabla.
- `uq_reserva_espacio`: no se repite la combinación de `id_reserva` y `id_espacio`.

## pago

Cada pago de una reserva: la seña, un pago a cuenta o el saldo. Su total es la suma de sus detalles. Un pago
registrado no se puede modificar ni borrar (RN32): si hubo un error, queda a la vista en el historial.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_pago` | INT | Sí | PK | Identificador del pago. |
| `id_reserva` | INT | Sí | FK → reserva | Reserva que se está pagando. |
| `id_usuario_registro` | INT | Sí | FK → usuario | Quién cobró y registró el pago (RN25). |
| `nro_ticket` | VARCHAR(30) | No | UQ | Número del ticket que se le da al cliente: números, con un guion si tiene punto de venta (0001-00001234). Un ticket no se usa dos veces (RN32). |
| `fecha` | DATETIME | Sí | — | Cuándo se registró el pago. Por defecto, el momento en que se guarda. |
| `concepto` | VARCHAR(60) | Sí | — | Seña, Pago a cuenta o Saldo. |

Además:

- `uq_pago_ticket` y `ck_pago_ticket`: el número de ticket no se repite y tiene la forma de arriba (RN32).
- `trg_pago_sin_modificar` y `trg_pago_sin_borrar`: la base rechaza cualquier cambio o borrado de un pago,
  venga de la API o de una consulta escrita a mano (RN32).

## detalle_pago

La parte de un pago hecha con un medio. Un pago de $175.000 puede ser $100.000 en efectivo y $75.000 por transferencia.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_detalle_pago` | INT | Sí | PK | Identificador del detalle. |
| `id_pago` | INT | Sí | FK → pago | Pago al que pertenece. |
| `id_tipo_pago` | INT | Sí | FK → tipo_pago | Medio con el que se pagó esta parte. |
| `monto` | DECIMAL(12,2) | Sí | — | Importe pagado con ese medio, en pesos. |

Además:

- `ck_dp_monto`: el monto del detalle es mayor a cero.
- `trg_detalle_pago_sin_modificar` y `trg_detalle_pago_sin_borrar`: igual que en `pago`, un detalle
  registrado no se cambia ni se borra (RN32). Por eso el `ON DELETE CASCADE` de `fk_dp_pago` nunca llega a
  usarse: un pago no se puede borrar.

## tipo_pago

Los medios de pago que acepta el complejo.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_tipo_pago` | INT | Sí | PK | Identificador del medio de pago. |
| `nombre` | VARCHAR(40) | Sí | UQ | Efectivo, Transferencia... No se repite. |
| `activo` | BOOLEAN | Sí | — | FALSE = dado de baja: no se acepta en pagos nuevos. Por defecto, TRUE. |

Además:

- `ck_tipo_pago_activo_bool`: `activo` solo vale 0 o 1.

## empleado

Las personas que trabajan en el complejo. Un empleado que usa el sistema tiene su usuario (RN25). No se borra:
se da de baja, porque su usuario quedó anotado en lo que registró (RN26).

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_empleado` | INT | Sí | PK | Identificador del empleado. Su domicilio está en `domicilio`, que lo apunta (S6). |
| `dni` | VARCHAR(10) | Sí | UQ | Solo números, de 7 u 8 dígitos. No se repite. |
| `nombre` | VARCHAR(60) | Sí | — | Nombre. Solo letras, como en `cliente`. |
| `apellido` | VARCHAR(60) | Sí | — | Apellido. |
| `telefono` | VARCHAR(15) | No | — | Teléfono de contacto: de 7 a 15 números. |
| `email` | VARCHAR(120) | No | — | Correo electrónico. Adonde llega el código para recuperar la clave (RN29). |
| `cargo` | VARCHAR(60) | Sí | — | Su puesto, por ejemplo «Encargada de administración». |
| `activo` | BOOLEAN | Sí | — | FALSE = dado de baja: su usuario tampoco puede entrar (RN26). Por defecto, TRUE. |
| `fecha_alta` | DATETIME | Sí | — | Cuándo se lo registró. Por defecto, el momento en que se guarda. |

Además:

- `ck_empleado_dni`: el DNI tiene 7 u 8 dígitos, sin puntos.
- `ck_empleado_telefono`, `ck_empleado_nombre` y `ck_empleado_email`: las mismas reglas que en `cliente`.
- `ck_empleado_activo_bool`: `activo` solo vale 0 o 1.

## usuario

Con lo que un empleado inicia sesión (RN25). Cada usuario es de un empleado y tiene un perfil, que dice qué
puede hacer (RN19). No se borra: se da de baja (RN26).

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_usuario` | INT | Sí | PK | Identificador del usuario. |
| `id_empleado` | INT | Sí | FK → empleado, UQ | De quién es. Un empleado tiene a lo sumo un usuario (S8). |
| `id_perfil` | INT | Sí | FK → perfil | Su perfil. Uno solo (S8). |
| `nombre_usuario` | VARCHAR(50) | Sí | UQ | Con el que inicia sesión. No se repite, sin importar mayúsculas. |
| `clave_hash` | VARCHAR(255) | Sí | — | La clave no se guarda: se guarda su hash con sal (PBKDF2), que no se puede volver atrás. |
| `activo` | BOOLEAN | Sí | — | FALSE = dado de baja: no puede iniciar sesión y su token deja de valer (RN26). Por defecto, TRUE. |
| `debe_cambiar_clave` | BOOLEAN | Sí | — | TRUE = entró con una clave temporal que le puso el administrador: hasta que la cambie, no puede hacer otra cosa (RN29). Por defecto, FALSE. |
| `intentos_fallidos` | TINYINT UNSIGNED | Sí | — | Claves incorrectas seguidas. Vuelve a 0 al entrar bien. Por defecto, 0. |
| `bloqueado_hasta` | DATETIME | No | — | Si llegó a 5 claves incorrectas seguidas, hasta cuándo no puede entrar: 15 minutos (RN30). Vacío = no está bloqueado. |
| `fecha_alta` | DATETIME | Sí | — | Cuándo se creó. Por defecto, el momento en que se guarda. |
| `ultimo_ingreso` | DATETIME | No | — | La última vez que inició sesión. Vacío = nunca entró. |

Además:

- `ck_usuario_nombre`: el nombre de usuario tiene de 3 a 50 letras sin tilde, números, punto, guion o guion bajo.
- `ck_usuario_activo_bool` y `ck_usuario_debe_cambiar_clave_bool`: `activo` y `debe_cambiar_clave` solo valen 0 o 1.

## perfil

Un rol dentro del sistema, por ejemplo Administrador. Tiene los permisos que se le asignan, sin jerarquía
(RN19; S7 sigue descartado).

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_perfil` | INT | Sí | PK | Identificador del perfil. |
| `nombre` | VARCHAR(50) | Sí | UQ | Nombre del perfil. No se repite. |
| `descripcion` | VARCHAR(200) | No | — | Para qué es. |

## permiso

Cada cosa que se puede habilitar, por ejemplo `TARIFAS_GESTIONAR` (RN12). Los códigos los usa la API: se cargan
con los datos iniciales y no se crean desde el sistema. Consultar no pide permiso: alcanza con haber iniciado
sesión.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_permiso` | INT | Sí | PK | Identificador del permiso. |
| `codigo` | VARCHAR(50) | Sí | UQ | El código que controla la API. No se repite. |
| `descripcion` | VARCHAR(150) | Sí | — | Qué habilita. |

## perfil_permiso

Tabla intermedia de la relación muchos a muchos entre `perfil` y `permiso`: qué permisos tiene cada perfil.
Cuáles van en cada perfil es un supuesto (C18).

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_perfil` | INT | Sí | PK, FK → perfil | El perfil. Si se borra el perfil, se borran sus filas (`ON DELETE CASCADE`). |
| `id_permiso` | INT | Sí | PK, FK → permiso | El permiso que tiene. |

La clave primaria es compuesta: las dos columnas juntas. Así un perfil no puede tener dos veces el mismo
permiso.

## historial_cambio

El historial de cambios (RN31, corrección del 01/12/2026): cada alta, modificación y baja de cualquier tabla,
con quién la hizo, cuándo, qué valores tenía antes y cuáles después, y por qué. Lo escribe la API sola, en la
misma transacción que el cambio: si el cambio se guarda, su fila del historial también, y si falla, ninguno
de los dos. Así se ve, por ejemplo, si alguien bajó el precio de una reserva, la cobró y después lo volvió a
subir. Nadie lo puede modificar ni borrar, ni siquiera desde MySQL (ver [Triggers](#triggers)).

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_historial` | BIGINT | Sí | PK | Identificador. BIGINT porque es la tabla que más crece. |
| `fecha_hora` | DATETIME(3) | Sí | — | Cuándo pasó, con milésimas: ordena dos cambios del mismo segundo. Por defecto, el momento en que se guarda. |
| `id_usuario` | INT | No | FK → usuario | Quién lo hizo. Vacío = lo hizo el sistema solo: vencer una reserva sin seña, renovar las semanas de un turno fijo, bloquear un usuario. |
| `tabla` | VARCHAR(30) | Sí | — | La tabla donde cambió algo: reserva, pago, tarifa, cliente... |
| `id_registro` | INT | Sí | — | La clave primaria de la fila que cambió, en esa tabla. No es una clave foránea: puede ser de cualquier tabla. |
| `id_reserva` | INT | No | FK → reserva | La reserva a la que pertenece el cambio, si es de una reserva, de sus espacios o de sus pagos. Sirve para ver toda la historia de una reserva junta. |
| `accion` | ENUM('Alta', 'Modificacion', 'Baja') | Sí | — | Qué pasó. Baja es una fila que se borró (por ejemplo, un espacio que se saca de una reserva). Una baja lógica (dar de baja un cliente, cancelar una reserva) es una Modificacion del campo `activo` o `estado`. |
| `detalle` | JSON | No | — | Los campos que cambiaron, con su valor de antes y de después: `[{"campo": "monto_total", "antes": 350000, "despues": 300000}]`. Las claves y los códigos no se guardan: en su lugar va `******`. |
| `motivo` | VARCHAR(200) | No | — | Lo que escribió el usuario (por qué cancela, por qué cambia un precio) o qué hizo el sistema. |

Además:

- `trg_historial_sin_modificar` y `trg_historial_sin_borrar`: la base rechaza cualquier cambio o borrado.
- Los cambios de `ultimo_ingreso` e `intentos_fallidos` de un usuario no se anotan: pasan en cada inicio de
  sesión y no cambian nada de lo que el usuario puede hacer. El bloqueo, en cambio, sí se anota.

## recuperacion_clave

Los códigos para recuperar una clave olvidada (RN29). Quien se olvidó la clave pide un código desde la pantalla
de inicio de sesión; la API lo manda al email del empleado y guarda acá su hash, nunca el código.

| Columna | Tipo | Obligatorio | Clave | Qué guarda |
| --- | --- | --- | --- | --- |
| `id_recuperacion` | INT | Sí | PK | Identificador. |
| `id_usuario` | INT | Sí | FK → usuario | De quién es el código. |
| `codigo_hash` | VARCHAR(255) | Sí | — | El hash del código de 6 números (PBKDF2, como las claves). |
| `fecha_solicitud` | DATETIME | Sí | — | Cuándo se pidió. Por defecto, el momento en que se guarda. |
| `vence` | DATETIME | Sí | — | Hasta cuándo vale: 15 minutos después de pedirlo. |
| `intentos` | TINYINT UNSIGNED | Sí | — | Cuántas veces se escribió mal. Con 5, el código deja de valer. Por defecto, 0. |
| `usado` | BOOLEAN | Sí | — | TRUE = ya se usó, o se pidió uno nuevo después. Un código sirve una sola vez. Por defecto, FALSE. |

Además:

- `ck_recuperacion_vence`: vence después de pedirse.
- `ck_recuperacion_intentos`: no pasa de 5 intentos.
- `ck_recuperacion_usado_bool`: `usado` solo vale 0 o 1.
- La API no deja pedir más de 3 códigos por hora para el mismo usuario, y responde lo mismo exista o no el
  usuario, para que nadie pueda averiguar qué usuarios hay.

## Triggers

Un trigger es código que MySQL corre solo antes o después de un INSERT, UPDATE o DELETE. Estos frenan el
cambio con `SIGNAL`, que lo hace fallar con un mensaje. El mensaje empieza con la regla entre corchetes, y la
API lo usa para responder un error 422 con esa regla.

| Trigger | Tabla | Cuándo | Qué hace |
| --- | --- | --- | --- |
| `trg_historial_sin_modificar` | historial_cambio | BEFORE UPDATE | Rechaza el cambio: «[HISTORIAL] El historial de cambios no se puede modificar.» |
| `trg_historial_sin_borrar` | historial_cambio | BEFORE DELETE | Rechaza el borrado. |
| `trg_pago_sin_modificar` | pago | BEFORE UPDATE | Rechaza el cambio: «[PAGO] Un pago registrado no se puede modificar.» (RN32) |
| `trg_pago_sin_borrar` | pago | BEFORE DELETE | Rechaza el borrado (RN32). |
| `trg_detalle_pago_sin_modificar` | detalle_pago | BEFORE UPDATE | Igual que en pago (RN32). |
| `trg_detalle_pago_sin_borrar` | detalle_pago | BEFORE DELETE | Igual que en pago (RN32). |
| `trg_reserva_cliente_activo` | reserva | BEFORE INSERT | Si el cliente está dado de baja: «[RN11] El cliente está dado de baja: no se le pueden registrar reservas.» |
| `trg_turno_fijo_cliente_activo` | turno_fijo | BEFORE INSERT | Lo mismo con los turnos fijos (RN11). |

## Índices agregados

MySQL crea por su cuenta los índices de las claves primarias, foráneas y únicas. Además se agregaron
estos, para las consultas más frecuentes:

- `ix_reserva_horario`, en `reserva` (estado, fecha_hora_inicio, fecha_hora_fin): lo usan el calendario y el control de superposición (RN01), que buscan por estado y horario.
- `ix_re_espacio`, en `reserva_espacio` (id_espacio, id_reserva): sirve para encontrar rápido las reservas de un espacio.
- `ix_historial_reserva`, en `historial_cambio` (id_reserva, fecha_hora): la historia de una reserva, en orden.
- `ix_historial_registro`, en `historial_cambio` (tabla, id_registro): la historia de un cliente, una tarifa o un usuario.
- `ix_historial_fecha`, en `historial_cambio` (fecha_hora): la búsqueda por fechas de la pantalla del historial.
