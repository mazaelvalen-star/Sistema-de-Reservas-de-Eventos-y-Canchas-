-- =====================================================================
--  Sistema de reservas del Complejo ATEP · Grupo N.º 5
--  01_esquema.sql — crea la base de datos y las 17 tablas del DER v9
--
--  Fuente: "DER Complejo ATEP", versión 9 (01/12/2026) del grupo.
--  La v9 aplica las correcciones de la cátedra en la presentación del
--  01/12/2026:
--    · CLIENTE guarda su fecha de alta, el usuario responsable del alta y
--      si está activo (booleano): los clientes no se borran, se dan de baja.
--    · EMPLEADO guarda su fecha de alta y su email (para recuperar la clave).
--    · DOMICILIO dice de quién es con un campo enumerado (Cliente o Empleado)
--      y el id de esa persona: la clave foránea pasó de la persona al domicilio.
--    · RESERVA: el armado se elige de listas (cantidad de mesas y sillas por
--      mesa, hasta 12) y la decoración es un sí/no (lleva_decoracion).
--    · Teléfonos y nombres: la base acepta solo números o solo letras.
--    · HISTORIAL_CAMBIO: cada alta, cambio y baja queda registrado con quién
--      lo hizo y cuándo, y nadie lo puede modificar ni borrar.
--    · RECUPERACION_CLAVE: los códigos que se mandan por email para
--      recuperar una clave olvidada.
--    · TARIFA guarda fecha y hora de cada precio: ningún cambio se pisa, ni
--      siquiera dos en el mismo día.
--    · Un pago registrado no se puede modificar ni borrar, ni el número de
--      ticket se puede repetir.
--  09/12/2026: cada sí/no (BOOLEAN) lleva un CHECK que solo deja 0 o 1.
--  MySQL guarda BOOLEAN como un número, y sin el CHECK aceptaba un 7.
--  tarifa.vigente, el único sí/no que seguía como TINYINT, pasó a BOOLEAN.
--  La v8 sumó la seña mínima de cada ESPACIO (RN15) y los eventos oficiales
--  del gremio (RN24). La v7 volvió a poner el acceso al sistema (RN25).
--  Las marcas SUPUESTO S4, S6 y S8 son los supuestos del DER que falta
--  confirmar con el complejo. Están explicados en docs/supuestos.md.
--  Requiere MySQL 8.0.16 o superior: desde esa versión MySQL respeta
--  las restricciones CHECK (antes las ignoraba sin avisar).
--
--  OJO: borra la base si ya existe. Usarlo solo en desarrollo.
-- =====================================================================

-- Que el archivo se lea como UTF-8 aunque el cliente use otra codificación
-- (sin esto, "Salón" puede guardarse como "SalÃ³n" y los nombres con tilde no
-- pasarían los controles de "solo letras").
SET NAMES utf8mb4;

DROP DATABASE IF EXISTS atep_reservas;
CREATE DATABASE atep_reservas
  CHARACTER SET utf8mb4            -- acepta tildes, ñ y emojis
  COLLATE utf8mb4_0900_ai_ci;      -- compara sin distinguir mayúsculas ni tildes
USE atep_reservas;

-- Los controles de caracteres usan expresiones regulares (REGEXP):
--   solo números:  '^[0-9]{7,15}$'
--   solo letras:   '^[[:alpha:]][[:alpha:] ''.-]*$'  letras con tilde, ñ, espacios, apóstrofo,
--                                                    punto y guion; empieza con una letra.
-- Son las mismas que valida la API (DTOs/Validaciones.cs): la base es la última barrera.

-- Los sí/no se declaran BOOLEAN. MySQL no tiene un tipo booleano propio: BOOLEAN es otro nombre de
-- TINYINT(1), y por eso Workbench y DESCRIBE muestran tinyint(1). Por dentro es un número que va de
-- -128 a 127, así que cada sí/no lleva un CHECK que solo deja 0 (FALSE) o 1 (TRUE). Los CHECK
-- terminan en _bool. Los TINYINT UNSIGNED que quedan (intentos, mesas, sillas) son cantidades.

-- ---------------------------------------------------------------------
--  Personas: EMPLEADO, CLIENTE y su DOMICILIO
--  Los clientes no usan el sistema: los carga la administración.
-- ---------------------------------------------------------------------

-- Las personas que trabajan en el complejo. Solo las que usan el sistema tienen usuario.
CREATE TABLE empleado (
  id_empleado   INT           NOT NULL AUTO_INCREMENT,
  dni           VARCHAR(10)   NOT NULL,
  nombre        VARCHAR(60)   NOT NULL,
  apellido      VARCHAR(60)   NOT NULL,
  telefono      VARCHAR(15)   NULL,                    -- solo números, con la característica
  email         VARCHAR(120)  NULL,                    -- adonde llega el código para recuperar la clave
  cargo         VARCHAR(60)   NOT NULL,                -- ej.: Administrativa, Jefe del complejo
  activo        BOOLEAN       NOT NULL DEFAULT TRUE,   -- RN26: no se borra, se da de baja
  fecha_alta    DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT pk_empleado            PRIMARY KEY (id_empleado),
  CONSTRAINT uq_empleado_dni        UNIQUE (dni),
  CONSTRAINT ck_empleado_dni        CHECK (dni REGEXP '^[0-9]{7,8}$'),
  CONSTRAINT ck_empleado_telefono   CHECK (telefono IS NULL OR telefono REGEXP '^[0-9]{7,15}$'),
  CONSTRAINT ck_empleado_nombre     CHECK (nombre REGEXP '^[[:alpha:]][[:alpha:] ''.-]*$'
                                       AND apellido REGEXP '^[[:alpha:]][[:alpha:] ''.-]*$'),
  CONSTRAINT ck_empleado_email      CHECK (email IS NULL OR email REGEXP '^[^@ ]+@[^@ ]+[.][^@ ]+$'),
  CONSTRAINT ck_empleado_activo_bool CHECK (activo IN (0, 1))
);

-- ---------------------------------------------------------------------
--  Acceso al sistema: PERFIL, PERMISO, PERFIL_PERMISO y USUARIO
--  RN25: cada persona que usa el sistema entra con su usuario y su clave,
--  y lo que registra queda a su nombre.
--  RN19: cada usuario tiene un perfil, y el perfil dice qué puede hacer.
-- ---------------------------------------------------------------------
CREATE TABLE perfil (
  id_perfil    INT           NOT NULL AUTO_INCREMENT,
  nombre       VARCHAR(50)   NOT NULL,
  descripcion  VARCHAR(200)  NULL,
  CONSTRAINT pk_perfil         PRIMARY KEY (id_perfil),
  CONSTRAINT uq_perfil_nombre  UNIQUE (nombre)
);

CREATE TABLE permiso (
  id_permiso   INT           NOT NULL AUTO_INCREMENT,
  codigo       VARCHAR(50)   NOT NULL,   -- lo que pide la API, ej. TARIFAS_GESTIONAR
  descripcion  VARCHAR(150)  NOT NULL,
  CONSTRAINT pk_permiso         PRIMARY KEY (id_permiso),
  CONSTRAINT uq_permiso_codigo  UNIQUE (codigo)
);

-- Muchos a muchos: un perfil tiene varios permisos y un permiso puede estar en varios perfiles.
-- La clave primaria compuesta impide repetir el mismo permiso en un perfil.
CREATE TABLE perfil_permiso (
  id_perfil   INT  NOT NULL,
  id_permiso  INT  NOT NULL,
  CONSTRAINT pk_perfil_permiso          PRIMARY KEY (id_perfil, id_permiso),
  -- CASCADE: si se borra un perfil (solo se puede si no tiene usuarios), se van sus permisos.
  CONSTRAINT fk_perfil_permiso_perfil   FOREIGN KEY (id_perfil) REFERENCES perfil (id_perfil) ON DELETE CASCADE,
  CONSTRAINT fk_perfil_permiso_permiso  FOREIGN KEY (id_permiso) REFERENCES permiso (id_permiso)
);

CREATE TABLE usuario (
  id_usuario          INT               NOT NULL AUTO_INCREMENT,
  id_empleado         INT               NOT NULL,     -- todo usuario es de un empleado
  id_perfil           INT               NOT NULL,     -- RN19: un solo perfil
  nombre_usuario      VARCHAR(50)       NOT NULL,     -- con el que inicia sesión
  clave_hash          VARCHAR(255)      NOT NULL,     -- nunca la clave: su hash con sal (PBKDF2)
  activo              BOOLEAN           NOT NULL DEFAULT TRUE,    -- RN26: dado de baja, no entra
  -- RN29: la clave que pone el administrador (al crear el usuario o al blanquearla) la conoce él;
  -- hasta que el usuario la cambie por una propia, no puede hacer otra cosa.
  debe_cambiar_clave  BOOLEAN           NOT NULL DEFAULT FALSE,
  -- RN30: después de 5 claves incorrectas seguidas, el usuario queda bloqueado unos minutos.
  intentos_fallidos   TINYINT UNSIGNED  NOT NULL DEFAULT 0,
  bloqueado_hasta     DATETIME          NULL,         -- NULL = no está bloqueado
  fecha_alta          DATETIME          NOT NULL DEFAULT CURRENT_TIMESTAMP,
  ultimo_ingreso      DATETIME          NULL,
  CONSTRAINT pk_usuario           PRIMARY KEY (id_usuario),
  CONSTRAINT uq_usuario_nombre    UNIQUE (nombre_usuario),
  -- UNIQUE sobre la FK: un empleado tiene a lo sumo un usuario (uno a uno).
  -- SUPUESTO S8: un usuario por empleado y un perfil por usuario.
  CONSTRAINT uq_usuario_empleado  UNIQUE (id_empleado),
  CONSTRAINT fk_usuario_empleado  FOREIGN KEY (id_empleado) REFERENCES empleado (id_empleado),
  -- Sin ON DELETE: MySQL usa RESTRICT y no deja borrar un perfil que tiene usuarios.
  CONSTRAINT fk_usuario_perfil    FOREIGN KEY (id_perfil) REFERENCES perfil (id_perfil),
  CONSTRAINT ck_usuario_nombre    CHECK (nombre_usuario REGEXP '^[A-Za-z0-9._-]{3,50}$'),
  CONSTRAINT ck_usuario_activo_bool              CHECK (activo IN (0, 1)),
  CONSTRAINT ck_usuario_debe_cambiar_clave_bool  CHECK (debe_cambiar_clave IN (0, 1))
);

-- Los clientes no se borran: se dan de baja (activo = FALSE) y conservan su historial (RN11).
CREATE TABLE cliente (
  id_cliente       INT           NOT NULL AUTO_INCREMENT,
  dni              VARCHAR(10)   NOT NULL,       -- texto: es un identificador, no se hacen cuentas
  nombre           VARCHAR(60)   NOT NULL,
  apellido         VARCHAR(60)   NOT NULL,
  telefono         VARCHAR(15)   NOT NULL,       -- solo números, con la característica
  email            VARCHAR(120)  NULL,
  -- SUPUESTO S4: la afiliación es un dato del cliente; no se guarda su vigencia ni el grupo familiar.
  es_afiliado      BOOLEAN       NOT NULL DEFAULT FALSE,
  nro_afiliado     VARCHAR(20)   NULL,
  activo           BOOLEAN       NOT NULL DEFAULT TRUE,   -- FALSE = dado de baja: no se le registran reservas
  fecha_alta       DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
  id_usuario_alta  INT           NOT NULL,                -- el usuario responsable del alta (RN25)
  CONSTRAINT pk_cliente            PRIMARY KEY (id_cliente),
  CONSTRAINT uq_cliente_dni        UNIQUE (dni),
  CONSTRAINT fk_cliente_usuario    FOREIGN KEY (id_usuario_alta) REFERENCES usuario (id_usuario),
  CONSTRAINT ck_cliente_dni        CHECK (dni REGEXP '^[0-9]{7,8}$'),
  CONSTRAINT ck_cliente_telefono   CHECK (telefono REGEXP '^[0-9]{7,15}$'),
  CONSTRAINT ck_cliente_nombre     CHECK (nombre REGEXP '^[[:alpha:]][[:alpha:] ''.-]*$'
                                      AND apellido REGEXP '^[[:alpha:]][[:alpha:] ''.-]*$'),
  CONSTRAINT ck_cliente_email      CHECK (email IS NULL OR email REGEXP '^[^@ ]+@[^@ ]+[.][^@ ]+$'),
  CONSTRAINT ck_cliente_nro_afiliado CHECK (nro_afiliado IS NULL OR nro_afiliado REGEXP '^[A-Za-z0-9]+([/-][A-Za-z0-9]+)*$'),
  -- RN08: la tarifa de afiliado exige registrar el número de afiliado.
  CONSTRAINT ck_cliente_afiliado   CHECK (es_afiliado = FALSE OR nro_afiliado IS NOT NULL),
  CONSTRAINT ck_cliente_es_afiliado_bool  CHECK (es_afiliado IN (0, 1)),
  CONSTRAINT ck_cliente_activo_bool       CHECK (activo IN (0, 1))
);

-- El domicilio dice de quién es: un campo enumerado (Cliente o Empleado) y el id de esa persona,
-- en la columna de su tabla. Así cada id sigue teniendo su clave foránea, y la base controla que
-- la persona exista. El CHECK obliga a que el tipo coincida con el id que está cargado.
-- SUPUESTO S6: cada persona tiene un solo domicilio (por eso los UNIQUE), y un domicilio es de
-- una sola persona. Si hiciera falta más de uno por persona, alcanza con quitar los UNIQUE.
CREATE TABLE domicilio (
  id_domicilio   INT                          NOT NULL AUTO_INCREMENT,
  tipo_titular   ENUM('Cliente', 'Empleado')  NOT NULL,
  id_cliente     INT                          NULL,       -- cargado si tipo_titular = 'Cliente'
  id_empleado    INT                          NULL,       -- cargado si tipo_titular = 'Empleado'
  calle          VARCHAR(80)                  NOT NULL,
  numero         VARCHAR(10)                  NOT NULL,   -- texto: puede ser "S/N" o "1250 bis"
  piso_depto     VARCHAR(20)                  NULL,
  barrio         VARCHAR(60)                  NULL,
  localidad      VARCHAR(60)                  NOT NULL,
  codigo_postal  VARCHAR(10)                  NULL,
  CONSTRAINT pk_domicilio            PRIMARY KEY (id_domicilio),
  CONSTRAINT uq_domicilio_cliente    UNIQUE (id_cliente),
  CONSTRAINT uq_domicilio_empleado   UNIQUE (id_empleado),
  CONSTRAINT fk_domicilio_cliente    FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente),
  CONSTRAINT fk_domicilio_empleado   FOREIGN KEY (id_empleado) REFERENCES empleado (id_empleado),
  CONSTRAINT ck_domicilio_titular    CHECK ((tipo_titular = 'Cliente'  AND id_cliente IS NOT NULL AND id_empleado IS NULL)
                                         OR (tipo_titular = 'Empleado' AND id_empleado IS NOT NULL AND id_cliente IS NULL)),
  CONSTRAINT ck_domicilio_numero     CHECK (numero REGEXP '^([0-9]{1,6}( bis)?|S/N)$'),
  -- Código postal de 4 números (4000) o el CPA de 8 caracteres (T4000ABC).
  CONSTRAINT ck_domicilio_cp         CHECK (codigo_postal IS NULL OR codigo_postal REGEXP '^([0-9]{4}|[A-Za-z][0-9]{4}[A-Za-z]{3})$')
);

-- ---------------------------------------------------------------------
--  Lo que se alquila: ESPACIO y su TARIFA
-- ---------------------------------------------------------------------
CREATE TABLE espacio (
  id_espacio   INT           NOT NULL AUTO_INCREMENT,
  nombre       VARCHAR(60)   NOT NULL,
  tipo         VARCHAR(20)   NOT NULL,                -- las canchas se cobran por hora y sin seña (RN07, RN20)
  descripcion  VARCHAR(300)  NULL,                    -- servicios incluidos
  capacidad    INT           NOT NULL,
  habilitado   BOOLEAN       NOT NULL DEFAULT TRUE,   -- baja lógica: FALSE = no se puede reservar
  senia_minima DECIMAL(12,2) NULL,                    -- RN15: lo mínimo que hay que dejar de seña para reservarlo
  CONSTRAINT pk_espacio            PRIMARY KEY (id_espacio),
  CONSTRAINT uq_espacio_nombre     UNIQUE (nombre),
  CONSTRAINT ck_espacio_tipo       CHECK (tipo IN ('Salon', 'Quincho', 'Cantina', 'Cancha')),
  CONSTRAINT ck_espacio_capacidad  CHECK (capacidad > 0),
  -- RN15 (29/11/2026): la seña mínima depende del espacio. RN20: las canchas no llevan seña, así
  -- que no tienen; los demás espacios la tienen siempre (RN06: no se reserva sin seña).
  -- El IS NOT NULL hace falta: un CHECK que da NULL (desconocido) no rechaza la fila.
  CONSTRAINT ck_espacio_senia      CHECK ((tipo = 'Cancha' AND senia_minima IS NULL)
                                       OR (tipo <> 'Cancha' AND senia_minima IS NOT NULL AND senia_minima > 0)),
  CONSTRAINT ck_espacio_habilitado_bool  CHECK (habilitado IN (0, 1))
);

-- S3 (confirmado): hay un precio por espacio y condición, que no cambia por día ni por
-- horario; en las canchas es el precio de una hora (RN07).
-- RN27: cuando el precio cambia, el anterior no se pisa: se le pone fecha_hasta y se agrega
-- una fila nueva. La tarifa vigente es la que tiene fecha_hasta en NULL. Las reservas que no
-- están pagadas del todo pasan al precio vigente (RN21).
-- v9: las fechas guardan también la hora (con milésimas). Así cada cambio es una fila nueva,
-- aunque haya dos en el mismo día: nadie puede cambiar un precio, cobrar y volver a ponerlo sin
-- que quede a la vista. Un precio vale desde fecha_desde hasta fecha_hasta (sin incluirla).
CREATE TABLE tarifa (
  id_tarifa            INT            NOT NULL AUTO_INCREMENT,
  id_espacio           INT            NOT NULL,
  id_usuario_registro  INT            NOT NULL,   -- RN25: quién cargó el precio
  condicion            VARCHAR(20)    NOT NULL,   -- Afiliado / NoAfiliado
  monto                DECIMAL(12,2)  NOT NULL,   -- DECIMAL y no FLOAT: con plata no se redondea
  fecha_desde          DATETIME(3)    NOT NULL,   -- desde cuándo vale
  fecha_hasta          DATETIME(3)    NULL,       -- hasta cuándo valió; NULL = vigente
  -- Columna calculada por MySQL: TRUE si la tarifa está vigente y NULL si no. Junto con el
  -- UNIQUE de abajo, cada espacio y condición tiene a lo sumo una tarifa vigente
  -- (las filas con NULL no chocan entre sí). No lleva CHECK: MySQL la calcula y solo puede
  -- valer TRUE o NULL. La API no la usa.
  vigente              BOOLEAN        AS (CASE WHEN fecha_hasta IS NULL THEN TRUE END) VIRTUAL,
  CONSTRAINT pk_tarifa             PRIMARY KEY (id_tarifa),
  CONSTRAINT uq_tarifa_vigente     UNIQUE (id_espacio, condicion, vigente),
  CONSTRAINT uq_tarifa_desde       UNIQUE (id_espacio, condicion, fecha_desde),
  CONSTRAINT fk_tarifa_espacio     FOREIGN KEY (id_espacio) REFERENCES espacio (id_espacio),
  CONSTRAINT fk_tarifa_usuario     FOREIGN KEY (id_usuario_registro) REFERENCES usuario (id_usuario),
  CONSTRAINT ck_tarifa_condicion   CHECK (condicion IN ('Afiliado', 'NoAfiliado')),
  CONSTRAINT ck_tarifa_monto       CHECK (monto > 0),
  CONSTRAINT ck_tarifa_vigencia    CHECK (fecha_hasta IS NULL OR fecha_hasta >= fecha_desde)
);

CREATE TABLE tipo_pago (
  id_tipo_pago  INT          NOT NULL AUTO_INCREMENT,
  nombre        VARCHAR(40)  NOT NULL,
  activo        BOOLEAN      NOT NULL DEFAULT TRUE,
  CONSTRAINT pk_tipo_pago         PRIMARY KEY (id_tipo_pago),
  CONSTRAINT uq_tipo_pago_nombre  UNIQUE (nombre),
  CONSTRAINT ck_tipo_pago_activo_bool  CHECK (activo IN (0, 1))
);

-- ---------------------------------------------------------------------
--  RN22: TURNO_FIJO. Un cliente que juega en la misma cancha, el mismo día
--  y en el mismo horario todas las semanas, hasta que deja de venir.
--  Cada semana es una RESERVA que apunta a su turno: se paga cuando juegan
--  y, si una semana no van, se cancela esa reserva.
-- ---------------------------------------------------------------------
CREATE TABLE turno_fijo (
  id_turno_fijo        INT       NOT NULL AUTO_INCREMENT,
  id_cliente           INT       NOT NULL,
  id_espacio           INT       NOT NULL,   -- una cancha (lo controla la API: RN22)
  id_usuario_registro  INT       NOT NULL,   -- RN25: quién lo registró; también firma las semanas nuevas
  primer_inicio        DATETIME  NOT NULL,   -- el primer turno; se repite cada 7 días
  primer_fin           DATETIME  NOT NULL,
  fecha_baja           DATE      NULL,       -- cuando dejan de venir; NULL = sigue activo
  fecha_registro       DATETIME  NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT pk_turno_fijo          PRIMARY KEY (id_turno_fijo),
  CONSTRAINT fk_turno_fijo_cliente  FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente),
  CONSTRAINT fk_turno_fijo_espacio  FOREIGN KEY (id_espacio) REFERENCES espacio (id_espacio),
  CONSTRAINT fk_turno_fijo_usuario  FOREIGN KEY (id_usuario_registro) REFERENCES usuario (id_usuario),
  CONSTRAINT ck_turno_fijo_horario  CHECK (primer_fin > primer_inicio),
  -- RN23: las canchas se reservan por horas enteras.
  CONSTRAINT ck_turno_fijo_horas    CHECK (MOD(TIMESTAMPDIFF(MINUTE, primer_inicio, primer_fin), 60) = 0)
);

-- ---------------------------------------------------------------------
--  El centro del modelo: RESERVA, sus espacios y sus pagos
-- ---------------------------------------------------------------------
CREATE TABLE reserva (
  id_reserva           INT               NOT NULL AUTO_INCREMENT,
  id_cliente           INT               NULL,       -- el titular; NULL en un evento oficial del gremio (RN24)
  id_usuario_registro  INT               NOT NULL,   -- RN25: el empleado que la registró
  id_turno_fijo        INT               NULL,       -- RN22: la semana de un turno fijo; NULL en las demás
  fecha_hora_inicio    DATETIME          NOT NULL,   -- S2: horario con inicio y fin. Fecha y hora juntas,
  fecha_hora_fin       DATETIME          NOT NULL,   -- porque un evento puede terminar a las 4 del día siguiente
  lleva_decoracion     BOOLEAN           NOT NULL DEFAULT FALSE,   -- RN17: ¿ingresan antes a decorar? sí/no
  ingreso_decoracion   DATETIME          NULL,       -- RN17: si decoran, ocupan el espacio desde esta hora
  tipo_evento          VARCHAR(60)       NULL,
  cantidad_invitados   INT               NULL,       -- RN16: se informa al dejar la seña
  -- RN16: el armado se elige de listas: cuántas mesas y cuántas sillas por mesa (RN28: hasta 12).
  cantidad_mesas       TINYINT UNSIGNED  NULL,
  sillas_por_mesa      TINYINT UNSIGNED  NULL,
  detalle_armado       VARCHAR(500)      NULL,       -- RN16: lo que no entra en las listas (mesa dulce, tablón)
  monto_total          DECIMAL(12,2)     NOT NULL,   -- RN07; sigue la tarifa hasta pagarse del todo (RN21)
  evento_oficial       BOOLEAN           NOT NULL DEFAULT FALSE,   -- RN24: actividad del gremio, sin cliente y sin cargo
  estado               VARCHAR(20)       NOT NULL DEFAULT 'Pendiente',
  fecha_registro       DATETIME          NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT pk_reserva             PRIMARY KEY (id_reserva),
  CONSTRAINT fk_reserva_cliente     FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente),
  CONSTRAINT fk_reserva_usuario     FOREIGN KEY (id_usuario_registro) REFERENCES usuario (id_usuario),
  CONSTRAINT fk_reserva_turno_fijo  FOREIGN KEY (id_turno_fijo) REFERENCES turno_fijo (id_turno_fijo),
  -- Un turno fijo tiene una sola reserva por semana.
  CONSTRAINT uq_reserva_turno_semana UNIQUE (id_turno_fijo, fecha_hora_inicio),
  CONSTRAINT ck_reserva_horario     CHECK (fecha_hora_fin > fecha_hora_inicio),
  CONSTRAINT ck_reserva_decoracion  CHECK (ingreso_decoracion IS NULL OR ingreso_decoracion <= fecha_hora_inicio),
  -- El sí/no de la decoración y su hora van juntos: si decoran, hay hora; si no, no.
  CONSTRAINT ck_reserva_lleva_decoracion CHECK ((lleva_decoracion = FALSE AND ingreso_decoracion IS NULL)
                                             OR (lleva_decoracion = TRUE AND ingreso_decoracion IS NOT NULL)),
  CONSTRAINT ck_reserva_invitados   CHECK (cantidad_invitados IS NULL OR cantidad_invitados > 0),
  -- SUPUESTO C20: como mucho 50 mesas. RN28: como mucho 12 sillas por mesa.
  CONSTRAINT ck_reserva_mesas       CHECK (cantidad_mesas IS NULL OR cantidad_mesas BETWEEN 1 AND 50),
  CONSTRAINT ck_reserva_sillas      CHECK (sillas_por_mesa IS NULL OR sillas_por_mesa BETWEEN 1 AND 12),
  CONSTRAINT ck_reserva_armado      CHECK ((cantidad_mesas IS NULL) = (sillas_por_mesa IS NULL)),
  CONSTRAINT ck_reserva_monto       CHECK (monto_total >= 0),
  -- RN24 (29/11/2026): una actividad del gremio se anota como evento oficial: no tiene cliente,
  -- no se cobra y lleva el nombre de la actividad en tipo_evento. Las demás reservas tienen cliente.
  CONSTRAINT ck_reserva_evento_oficial CHECK ((evento_oficial = FALSE AND id_cliente IS NOT NULL)
                                           OR (evento_oficial = TRUE AND id_cliente IS NULL
                                               AND monto_total = 0 AND tipo_evento IS NOT NULL)),
  -- RN05 (Pendiente → Confirmada), RN10 (Cancelada) y C12 (Vencida).
  -- Solo una reserva confirmada ocupa el espacio (RN06).
  CONSTRAINT ck_reserva_estado      CHECK (estado IN ('Pendiente', 'Confirmada', 'Cancelada', 'Vencida')),
  CONSTRAINT ck_reserva_lleva_decoracion_bool  CHECK (lleva_decoracion IN (0, 1)),
  CONSTRAINT ck_reserva_evento_oficial_bool    CHECK (evento_oficial IN (0, 1))
);
-- Para el control de superposición y el calendario (búsquedas por horario).
CREATE INDEX ix_reserva_horario ON reserva (estado, fecha_hora_inicio, fecha_hora_fin);

CREATE TABLE reserva_espacio (
  id_reserva_espacio  INT  NOT NULL AUTO_INCREMENT,
  id_reserva          INT  NOT NULL,
  id_espacio          INT  NOT NULL,
  CONSTRAINT pk_reserva_espacio  PRIMARY KEY (id_reserva_espacio),
  -- El mismo espacio no puede figurar dos veces en una reserva.
  CONSTRAINT uq_reserva_espacio  UNIQUE (id_reserva, id_espacio),
  -- CASCADE: los renglones son parte de la reserva. (Igual, las reservas no se borran: RN10.)
  CONSTRAINT fk_re_reserva  FOREIGN KEY (id_reserva) REFERENCES reserva (id_reserva) ON DELETE CASCADE,
  CONSTRAINT fk_re_espacio  FOREIGN KEY (id_espacio) REFERENCES espacio (id_espacio)
);
-- La consulta de superposición arranca por el espacio.
CREATE INDEX ix_re_espacio ON reserva_espacio (id_espacio, id_reserva);

CREATE TABLE pago (
  id_pago              INT          NOT NULL AUTO_INCREMENT,
  id_reserva           INT          NOT NULL,
  id_usuario_registro  INT          NOT NULL,   -- RN25: quién cobró
  nro_ticket           VARCHAR(30)  NULL,       -- el número del ticket que se le dio al cliente
  fecha                DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  concepto             VARCHAR(60)  NOT NULL,   -- ej.: Seña, Pago a cuenta, Saldo
  CONSTRAINT pk_pago          PRIMARY KEY (id_pago),
  -- Un ticket no se usa para dos pagos. MySQL permite varios NULL en un UNIQUE: los pagos sin
  -- ticket (una transferencia, por ejemplo) no chocan entre sí.
  CONSTRAINT uq_pago_ticket   UNIQUE (nro_ticket),
  -- Sin CASCADE a propósito: un pago es un registro de plata y nunca se borra en cadena.
  CONSTRAINT fk_pago_reserva  FOREIGN KEY (id_reserva) REFERENCES reserva (id_reserva),
  CONSTRAINT fk_pago_usuario  FOREIGN KEY (id_usuario_registro) REFERENCES usuario (id_usuario),
  CONSTRAINT ck_pago_ticket   CHECK (nro_ticket IS NULL OR nro_ticket REGEXP '^[0-9]{1,8}(-[0-9]{1,8})?$')
);

-- Un pago se divide en detalles, uno por medio de pago: por ejemplo, la seña
-- se paga una parte en efectivo y otra por transferencia. El total del pago
-- es la suma de sus detalles.
CREATE TABLE detalle_pago (
  id_detalle_pago  INT            NOT NULL AUTO_INCREMENT,
  id_pago          INT            NOT NULL,
  id_tipo_pago     INT            NOT NULL,
  monto            DECIMAL(12,2)  NOT NULL,
  CONSTRAINT pk_detalle_pago  PRIMARY KEY (id_detalle_pago),
  CONSTRAINT fk_dp_pago       FOREIGN KEY (id_pago) REFERENCES pago (id_pago) ON DELETE CASCADE,
  CONSTRAINT fk_dp_tipo_pago  FOREIGN KEY (id_tipo_pago) REFERENCES tipo_pago (id_tipo_pago),
  CONSTRAINT ck_dp_monto      CHECK (monto > 0)
);

-- ---------------------------------------------------------------------
--  RN31: HISTORIAL_CAMBIO. Cada alta, cambio y baja que se guarda en el
--  sistema deja acá una fila: qué tabla y qué registro, qué campos
--  cambiaron (con el valor de antes y el de después), quién lo hizo,
--  cuándo y por qué. La escribe la API sola, en la misma transacción que el
--  cambio: no hay forma de guardar algo sin que quede registrado.
--  Los triggers de abajo impiden modificar o borrar una fila del historial.
-- ---------------------------------------------------------------------
CREATE TABLE historial_cambio (
  id_historial  BIGINT                                NOT NULL AUTO_INCREMENT,
  fecha_hora    DATETIME(3)                           NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  id_usuario    INT                                   NULL,       -- quién; NULL = lo hizo el sistema solo
  tabla         VARCHAR(30)                           NOT NULL,   -- reserva, pago, tarifa, cliente...
  id_registro   INT                                   NOT NULL,   -- la clave primaria de la fila que cambió
  id_reserva    INT                                   NULL,       -- la reserva a la que pertenece (reserva, sus espacios y sus pagos)
  accion        ENUM('Alta', 'Modificacion', 'Baja')  NOT NULL,
  detalle       JSON                                  NULL,       -- [{"campo": "monto_total", "antes": 350000, "despues": 300000}, ...]
  motivo        VARCHAR(200)                          NULL,       -- lo que escribió el usuario, o qué hizo el sistema
  CONSTRAINT pk_historial_cambio   PRIMARY KEY (id_historial),
  CONSTRAINT fk_historial_usuario  FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
  CONSTRAINT fk_historial_reserva  FOREIGN KEY (id_reserva) REFERENCES reserva (id_reserva)
);
CREATE INDEX ix_historial_reserva  ON historial_cambio (id_reserva, fecha_hora);
CREATE INDEX ix_historial_registro ON historial_cambio (tabla, id_registro);
CREATE INDEX ix_historial_fecha    ON historial_cambio (fecha_hora);

-- ---------------------------------------------------------------------
--  RN29: RECUPERACION_CLAVE. Cuando alguien se olvida la clave, la API le
--  manda un código de 6 números al email de su empleado. El código no se
--  guarda: se guarda su hash, como con las claves. Vence a los 15 minutos,
--  admite 5 intentos y sirve una sola vez.
-- ---------------------------------------------------------------------
CREATE TABLE recuperacion_clave (
  id_recuperacion  INT               NOT NULL AUTO_INCREMENT,
  id_usuario       INT               NOT NULL,
  codigo_hash      VARCHAR(255)      NOT NULL,
  fecha_solicitud  DATETIME          NOT NULL DEFAULT CURRENT_TIMESTAMP,
  vence            DATETIME          NOT NULL,
  intentos         TINYINT UNSIGNED  NOT NULL DEFAULT 0,
  usado            BOOLEAN           NOT NULL DEFAULT FALSE,   -- TRUE = ya no sirve: se usó, o se pidió uno nuevo
  CONSTRAINT pk_recuperacion_clave     PRIMARY KEY (id_recuperacion),
  CONSTRAINT fk_recuperacion_usuario   FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
  CONSTRAINT ck_recuperacion_vence     CHECK (vence > fecha_solicitud),
  CONSTRAINT ck_recuperacion_intentos  CHECK (intentos <= 5),
  CONSTRAINT ck_recuperacion_usado_bool  CHECK (usado IN (0, 1))
);

-- ---------------------------------------------------------------------
--  Triggers: lo que un CHECK no puede controlar.
--  Cada mensaje empieza con el código de la regla entre corchetes; la API
--  lo usa para responder con ese código (Errors/ManejadorDeErrores.cs).
-- ---------------------------------------------------------------------

-- RN31: el historial solo crece. Ni la API ni alguien con acceso a la base lo puede corregir.
CREATE TRIGGER trg_historial_sin_modificar BEFORE UPDATE ON historial_cambio FOR EACH ROW
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '[HISTORIAL] El historial de cambios no se puede modificar.';

CREATE TRIGGER trg_historial_sin_borrar BEFORE DELETE ON historial_cambio FOR EACH ROW
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '[HISTORIAL] El historial de cambios no se puede borrar.';

-- RN32: un pago registrado es plata que entró. No se corrige ni se borra: si hubo un error, queda
-- a la vista en el historial de la reserva.
CREATE TRIGGER trg_pago_sin_modificar BEFORE UPDATE ON pago FOR EACH ROW
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '[PAGO] Un pago registrado no se puede modificar.';

CREATE TRIGGER trg_pago_sin_borrar BEFORE DELETE ON pago FOR EACH ROW
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '[PAGO] Un pago registrado no se puede borrar.';

CREATE TRIGGER trg_detalle_pago_sin_modificar BEFORE UPDATE ON detalle_pago FOR EACH ROW
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '[PAGO] Un pago registrado no se puede modificar.';

CREATE TRIGGER trg_detalle_pago_sin_borrar BEFORE DELETE ON detalle_pago FOR EACH ROW
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '[PAGO] Un pago registrado no se puede borrar.';

-- RN11: a un cliente dado de baja no se le registran reservas ni turnos fijos nuevos. Estos dos
-- llevan un IF, así que van entre BEGIN y END, y hace falta cambiar el delimitador.
DELIMITER //

CREATE TRIGGER trg_reserva_cliente_activo BEFORE INSERT ON reserva FOR EACH ROW
BEGIN
  IF NEW.id_cliente IS NOT NULL
     AND EXISTS (SELECT 1 FROM cliente WHERE id_cliente = NEW.id_cliente AND activo = FALSE) THEN
    SIGNAL SQLSTATE '45000'
      SET MESSAGE_TEXT = '[RN11] El cliente está dado de baja: no se le pueden registrar reservas.';
  END IF;
END //

CREATE TRIGGER trg_turno_fijo_cliente_activo BEFORE INSERT ON turno_fijo FOR EACH ROW
BEGIN
  IF EXISTS (SELECT 1 FROM cliente WHERE id_cliente = NEW.id_cliente AND activo = FALSE) THEN
    SIGNAL SQLSTATE '45000'
      SET MESSAGE_TEXT = '[RN11] El cliente está dado de baja: no se le pueden registrar turnos fijos.';
  END IF;
END //

DELIMITER ;
