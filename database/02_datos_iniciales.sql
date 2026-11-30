-- =====================================================================
--  02_datos_iniciales.sql — datos para arrancar a desarrollar y probar
--  Correr después de 01_esquema.sql.
--
--  Los IDs van fijos para que los ejemplos de la guía y del archivo .http
--  funcionen igual en la computadora de cada integrante.
--  Todo lo marcado [PRUEBA] es inventado: hay que reemplazarlo por los
--  datos reales del complejo antes de la presentación.
-- =====================================================================
SET NAMES utf8mb4;
USE atep_reservas;

-- ---------------------------------------------------------------------
--  Domicilios de los clientes y de los empleados de prueba  [PRUEBA]
-- ---------------------------------------------------------------------
INSERT INTO domicilio (id_domicilio, calle, numero, piso_depto, barrio, localidad, codigo_postal) VALUES
  (1, 'Av. Siempre Viva', '742', NULL,   'Centro',       'San Miguel de Tucumán', '4000'),
  (2, 'Calle Falsa',      '123', '2° B', 'Barrio Norte', 'Yerba Buena',           '4107'),
  (3, 'Las Heras',        '450', NULL,   'Sur',          'San Miguel de Tucumán', '4000'),
  (4, 'Mendoza',          '1210', '1° A', 'Centro',      'San Miguel de Tucumán', '4000');

-- ---------------------------------------------------------------------
--  Clientes de prueba (personas inventadas)  [PRUEBA]
-- ---------------------------------------------------------------------
INSERT INTO cliente (id_cliente, id_domicilio, dni, nombre, apellido, telefono, email, es_afiliado, nro_afiliado) VALUES
  (1, 1, '30111222', 'María', 'Gómez', '381-555-0001', 'maria.gomez@ejemplo.com', TRUE,  'AF-10234'),
  (2, 2, '35222333', 'Juan',  'Pérez', '381-555-0002', NULL,                      FALSE, NULL);

-- ---------------------------------------------------------------------
--  Empleados de prueba  [PRUEBA: personas inventadas]
-- ---------------------------------------------------------------------
INSERT INTO empleado (id_empleado, id_domicilio, dni, nombre, apellido, telefono, cargo, activo) VALUES
  (1, 3, '28444555', 'Laura', 'Díaz', '381-555-0101', 'Encargada de administración', TRUE),
  (2, 4, '33666777', 'Pablo', 'Ruiz', '381-555-0102', 'Administrativo',              TRUE);

-- ---------------------------------------------------------------------
--  Perfiles y permisos (RN19). Consultar no pide permiso: alcanza con
--  haber iniciado sesión. Cada permiso habilita registrar o cambiar algo.
--  SUPUESTO C18: el complejo no dijo quién puede hacer qué; el reparto
--  sale de la entrevista (las tarifas las define el jefe, RN12).
-- ---------------------------------------------------------------------
INSERT INTO perfil (id_perfil, nombre, descripcion) VALUES
  (1, 'Administrador',  'Además de lo del administrativo, gestiona tarifas, espacios, medios de pago, empleados y usuarios'),
  (2, 'Administrativo', 'Registra clientes, reservas, turnos fijos y pagos');

INSERT INTO permiso (id_permiso, codigo, descripcion) VALUES
  (1, 'CLIENTES_GESTIONAR',    'Registrar, modificar y eliminar clientes'),
  (2, 'RESERVAS_GESTIONAR',    'Registrar, modificar y cancelar reservas y turnos fijos'),
  (3, 'PAGOS_REGISTRAR',       'Registrar pagos'),
  (4, 'TARIFAS_GESTIONAR',     'Definir, cambiar y quitar tarifas (RN12)'),
  (5, 'ESPACIOS_GESTIONAR',    'Registrar, modificar y dar de baja espacios'),
  (6, 'MEDIOS_PAGO_GESTIONAR', 'Registrar, modificar y dar de baja medios de pago'),
  (7, 'USUARIOS_GESTIONAR',    'Gestionar empleados, usuarios y perfiles');

INSERT INTO perfil_permiso (id_perfil, id_permiso) VALUES
  (1, 1), (1, 2), (1, 3), (1, 4), (1, 5), (1, 6), (1, 7),   -- Administrador: todos
  (2, 1), (2, 2), (2, 3);                                   -- Administrativo

-- ---------------------------------------------------------------------
--  Usuarios de prueba. Las claves NO están guardadas: clave_hash es el hash
--  PBKDF2 con sal que genera la API (PasswordHasher de ASP.NET Core).
--    admin           clave Admin.2026   (perfil Administrador)
--    administrativo  clave Atep.2026    (perfil Administrativo)
--  [PRUEBA] Antes de usar el sistema de verdad, cambiar las dos claves.
-- ---------------------------------------------------------------------
INSERT INTO usuario (id_usuario, id_empleado, id_perfil, nombre_usuario, clave_hash, activo, fecha_alta) VALUES
  (1, 1, 1, 'admin',
   'AQAAAAIAAYagAAAAECXVSbH4mm5R8ykCVLsasMA3Vhre+2XGg8qKzgRpMxrMX1Sg3JX93ekWfZWbN/IiXQ==',
   TRUE, '2026-11-25 20:00:00'),
  (2, 2, 2, 'administrativo',
   'AQAAAAIAAYagAAAAEPw5b2mcwQIkg/GUGUbKbNLmOI3pDQRRsgZMlwNyJsOCf5hd5y7eV1oa/I3ew5Wvug==',
   TRUE, '2026-11-25 20:00:00');

-- ---------------------------------------------------------------------
--  Espacios  [PRUEBA: Emiliano confirma nombres, capacidades y servicios]
-- ---------------------------------------------------------------------
-- RN15 (29/11/2026): cada espacio tiene su seña mínima, según su valor. La del salón,
-- $50.000, es la de la entrevista (C19); las de los quinchos y la cantina son de prueba.
-- Las canchas no llevan seña (RN20).
INSERT INTO espacio (id_espacio, nombre, tipo, descripcion, capacidad, habilitado, senia_minima) VALUES
  (1, 'Salón principal',   'Salon',   'Salón de eventos con cocina y baños', 200, TRUE, 50000.00),
  (2, 'Quincho 1',         'Quincho', 'Quincho con parrilla',                 50, TRUE, 20000.00),   -- [PRUEBA]
  (3, 'Quincho 2',         'Quincho', 'Quincho con parrilla',                 50, TRUE, 20000.00),   -- [PRUEBA]
  (4, 'Cantina',           'Cantina', NULL,                                   80, TRUE, 25000.00),   -- [PRUEBA]
  (5, 'Cancha de fútbol',  'Cancha',  NULL,                                   30, TRUE, NULL),
  (6, 'Cancha de básquet', 'Cancha',  NULL,                                   30, TRUE, NULL),
  (7, 'Cancha de pádel',   'Cancha',  NULL,                                    8, TRUE, NULL);

-- ---------------------------------------------------------------------
--  Tarifas vigentes: una por espacio y condición (S3). En las canchas, por
--  hora (RN07). Todas valen desde la entrevista y las cargó el admin.
--  Único dato confirmado: salón para afiliados, $350.000 (entrevista).
-- ---------------------------------------------------------------------
INSERT INTO tarifa (id_tarifa, id_espacio, id_usuario_registro, condicion, monto, fecha_desde, fecha_hasta) VALUES
  (1,  1, 1, 'Afiliado',   350000.00, '2026-10-16', NULL),   -- confirmado en la entrevista
  (2,  1, 1, 'NoAfiliado', 450000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (3,  2, 1, 'Afiliado',   120000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (4,  2, 1, 'NoAfiliado', 150000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (5,  3, 1, 'Afiliado',   120000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (6,  3, 1, 'NoAfiliado', 150000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (7,  4, 1, 'Afiliado',   150000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (8,  4, 1, 'NoAfiliado', 190000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (9,  5, 1, 'Afiliado',    40000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (10, 5, 1, 'NoAfiliado',  50000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (11, 6, 1, 'Afiliado',    30000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (12, 6, 1, 'NoAfiliado',  40000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (13, 7, 1, 'Afiliado',    20000.00, '2026-10-16', NULL),   -- [PRUEBA]
  (14, 7, 1, 'NoAfiliado',  25000.00, '2026-10-16', NULL);   -- [PRUEBA]

INSERT INTO tipo_pago (id_tipo_pago, nombre, activo) VALUES
  (1, 'Efectivo',      TRUE),
  (2, 'Transferencia', TRUE);

-- ---------------------------------------------------------------------
--  Una reserva confirmada de ejemplo: cumpleaños de 15 un viernes,
--  termina a las 4 del sábado y entran a decorar a la mañana (RN17).
--  La registró el administrativo, que también cobró la seña (RN25), en dos
--  partes: efectivo y transferencia (DETALLE_PAGO).
-- ---------------------------------------------------------------------
INSERT INTO reserva (id_reserva, id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin,
                     ingreso_decoracion, tipo_evento, cantidad_invitados, detalle_armado, monto_total,
                     estado, fecha_registro) VALUES
  (1, 1, 2, '2027-03-12 21:00:00', '2027-03-13 04:00:00', '2027-03-12 11:00:00',
   'Cumpleaños de 15', 150, 'Mesas redondas de 10, mesa principal al frente',
   350000.00, 'Confirmada', '2026-11-01 10:30:00');

INSERT INTO reserva_espacio (id_reserva_espacio, id_reserva, id_espacio) VALUES
  (1, 1, 1);

INSERT INTO pago (id_pago, id_reserva, id_usuario_registro, nro_ticket, fecha, concepto) VALUES
  (1, 1, 2, '0001-00001234', '2026-11-01 10:35:00', 'Seña');

INSERT INTO detalle_pago (id_detalle_pago, id_pago, id_tipo_pago, monto) VALUES
  (1, 1, 1, 100000.00),   -- efectivo
  (2, 1, 2,  75000.00);   -- transferencia
