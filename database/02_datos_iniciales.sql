-- =====================================================================
--  02_datos_iniciales.sql — datos para arrancar a desarrollar y probar
--  Correr después de 01_esquema.sql.
--
--  Los IDs van fijos para que los ejemplos de la guía y del archivo .http
--  funcionen igual en la computadora de cada integrante.
--  Todo lo marcado [PRUEBA] es inventado: hay que reemplazarlo por los
--  datos reales del complejo antes de usar el sistema de verdad.
-- =====================================================================
SET NAMES utf8mb4;
USE atep_reservas;

-- ---------------------------------------------------------------------
--  Empleados de prueba  [PRUEBA: personas inventadas]
--  El email es adonde les llega el código si se olvidan la clave (RN29).
-- ---------------------------------------------------------------------
INSERT INTO empleado (id_empleado, dni, nombre, apellido, telefono, email, cargo, activo, fecha_alta) VALUES
  (1, '28444555', 'Laura', 'Díaz', '3815550101', 'laura.diaz@ejemplo.com', 'Encargada de administración', TRUE, '2026-11-25 19:00:00'),
  (2, '33666777', 'Pablo', 'Ruiz', '3815550102', 'pablo.ruiz@ejemplo.com', 'Administrativo',              TRUE, '2026-11-25 19:00:00');

-- ---------------------------------------------------------------------
--  Perfiles y permisos (RN19). Consultar no pide permiso: alcanza con
--  haber iniciado sesión. Cada permiso habilita registrar o cambiar algo.
--  SUPUESTO C18: el complejo no dijo quién puede hacer qué; el reparto
--  sale de la entrevista (las tarifas las define el jefe, RN12).
-- ---------------------------------------------------------------------
INSERT INTO perfil (id_perfil, nombre, descripcion) VALUES
  (1, 'Administrador',  'Además de lo del administrativo, gestiona tarifas, espacios, medios de pago, empleados y usuarios, registra eventos oficiales y consulta el historial de cambios'),
  (2, 'Administrativo', 'Registra clientes, reservas, turnos fijos y pagos');

INSERT INTO permiso (id_permiso, codigo, descripcion) VALUES
  (1, 'CLIENTES_GESTIONAR',    'Registrar, modificar y dar de baja clientes'),
  (2, 'RESERVAS_GESTIONAR',    'Registrar, modificar y cancelar reservas y turnos fijos'),
  (3, 'PAGOS_REGISTRAR',       'Registrar pagos'),
  (4, 'TARIFAS_GESTIONAR',     'Definir, cambiar y quitar tarifas (RN12)'),
  (5, 'ESPACIOS_GESTIONAR',    'Registrar, modificar y dar de baja espacios'),
  (6, 'MEDIOS_PAGO_GESTIONAR', 'Registrar, modificar y dar de baja medios de pago'),
  (7, 'USUARIOS_GESTIONAR',    'Gestionar empleados, usuarios y perfiles'),
  (8, 'EVENTOS_OFICIALES',     'Registrar eventos oficiales del gremio, que no se cobran (RN24, RN33)'),
  (9, 'HISTORIAL_CONSULTAR',   'Consultar el historial de cambios de todo el sistema (RN31)');

INSERT INTO perfil_permiso (id_perfil, id_permiso) VALUES
  (1, 1), (1, 2), (1, 3), (1, 4), (1, 5), (1, 6), (1, 7), (1, 8), (1, 9),   -- Administrador: todos
  (2, 1), (2, 2), (2, 3);                                                   -- Administrativo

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
--  Clientes de prueba (personas inventadas)  [PRUEBA]
--  Los dio de alta el administrativo (usuario responsable).
-- ---------------------------------------------------------------------
INSERT INTO cliente (id_cliente, dni, nombre, apellido, telefono, email, es_afiliado, nro_afiliado,
                     activo, fecha_alta, id_usuario_alta) VALUES
  (1, '30111222', 'María', 'Gómez', '3815550001', 'maria.gomez@ejemplo.com', TRUE,  'AF-10234', TRUE, '2026-11-01 10:20:00', 2),
  (2, '35222333', 'Juan',  'Pérez', '3815550002', NULL,                      FALSE, NULL,       TRUE, '2026-11-26 09:15:00', 2);

-- ---------------------------------------------------------------------
--  Domicilios: el tipo dice de quién es cada uno, y el id va en la columna
--  de esa persona  [PRUEBA]
-- ---------------------------------------------------------------------
INSERT INTO domicilio (id_domicilio, tipo_titular, id_cliente, id_empleado, calle, numero, piso_depto, barrio, localidad, codigo_postal) VALUES
  (1, 'Cliente',  1,    NULL, 'Av. Siempre Viva', '742',  NULL,   'Centro',       'San Miguel de Tucumán', '4000'),
  (2, 'Cliente',  2,    NULL, 'Calle Falsa',      '123',  '2° B', 'Barrio Norte', 'Yerba Buena',           '4107'),
  (3, 'Empleado', NULL, 1,    'Las Heras',        '450',  NULL,   'Sur',          'San Miguel de Tucumán', '4000'),
  (4, 'Empleado', NULL, 2,    'Mendoza',          '1210', '1° A', 'Centro',       'San Miguel de Tucumán', '4000');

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
  (1,  1, 1, 'Afiliado',   350000.00, '2026-10-16 00:00:00', NULL),   -- confirmado en la entrevista
  (2,  1, 1, 'NoAfiliado', 450000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (3,  2, 1, 'Afiliado',   120000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (4,  2, 1, 'NoAfiliado', 150000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (5,  3, 1, 'Afiliado',   120000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (6,  3, 1, 'NoAfiliado', 150000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (7,  4, 1, 'Afiliado',   150000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (8,  4, 1, 'NoAfiliado', 190000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (9,  5, 1, 'Afiliado',    40000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (10, 5, 1, 'NoAfiliado',  50000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (11, 6, 1, 'Afiliado',    30000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (12, 6, 1, 'NoAfiliado',  40000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (13, 7, 1, 'Afiliado',    20000.00, '2026-10-16 00:00:00', NULL),   -- [PRUEBA]
  (14, 7, 1, 'NoAfiliado',  25000.00, '2026-10-16 00:00:00', NULL);   -- [PRUEBA]

INSERT INTO tipo_pago (id_tipo_pago, nombre, activo) VALUES
  (1, 'Efectivo',      TRUE),
  (2, 'Transferencia', TRUE);

-- ---------------------------------------------------------------------
--  Una reserva confirmada de ejemplo: cumpleaños de 15 un viernes,
--  termina a las 4 del sábado y entran a decorar a la mañana (RN17).
--  Piden 15 mesas de 10 sillas (RN28) y una mesa principal al frente.
--  La registró el administrativo, que también cobró la seña (RN25), en dos
--  partes: efectivo y transferencia (DETALLE_PAGO).
-- ---------------------------------------------------------------------
INSERT INTO reserva (id_reserva, id_cliente, id_usuario_registro, fecha_hora_inicio, fecha_hora_fin,
                     lleva_decoracion, ingreso_decoracion, tipo_evento, cantidad_invitados,
                     cantidad_mesas, sillas_por_mesa, detalle_armado, monto_total, estado, fecha_registro) VALUES
  (1, 1, 2, '2027-03-12 21:00:00', '2027-03-13 04:00:00',
   TRUE, '2027-03-12 11:00:00', 'Cumpleaños de 15', 150,
   15, 10, 'Mesas redondas, mesa principal al frente', 350000.00, 'Confirmada', '2026-11-01 10:30:00');

INSERT INTO reserva_espacio (id_reserva_espacio, id_reserva, id_espacio) VALUES
  (1, 1, 1);

INSERT INTO pago (id_pago, id_reserva, id_usuario_registro, nro_ticket, fecha, concepto) VALUES
  (1, 1, 2, '0001-00001234', '2026-11-01 10:35:00', 'Seña');

INSERT INTO detalle_pago (id_detalle_pago, id_pago, id_tipo_pago, monto) VALUES
  (1, 1, 1, 100000.00),   -- efectivo
  (2, 1, 2,  75000.00);   -- transferencia

-- ---------------------------------------------------------------------
--  El historial de cambios de la reserva de ejemplo (RN31), como lo
--  habría dejado la API: el alta, su espacio, el pago con sus dos medios y
--  la confirmación que trajo la seña.
-- ---------------------------------------------------------------------
INSERT INTO historial_cambio (id_historial, fecha_hora, id_usuario, tabla, id_registro, id_reserva, accion, detalle, motivo) VALUES
  (1, '2026-11-01 10:30:00.000', 2, 'reserva', 1, 1, 'Alta',
   '[{"campo": "id_cliente", "antes": null, "despues": 1},
     {"campo": "fecha_hora_inicio", "antes": null, "despues": "2027-03-12T21:00:00"},
     {"campo": "fecha_hora_fin", "antes": null, "despues": "2027-03-13T04:00:00"},
     {"campo": "lleva_decoracion", "antes": null, "despues": true},
     {"campo": "ingreso_decoracion", "antes": null, "despues": "2027-03-12T11:00:00"},
     {"campo": "tipo_evento", "antes": null, "despues": "Cumpleaños de 15"},
     {"campo": "cantidad_invitados", "antes": null, "despues": 150},
     {"campo": "cantidad_mesas", "antes": null, "despues": 15},
     {"campo": "sillas_por_mesa", "antes": null, "despues": 10},
     {"campo": "monto_total", "antes": null, "despues": 350000.00},
     {"campo": "estado", "antes": null, "despues": "Pendiente"}]', NULL),
  (2, '2026-11-01 10:30:00.000', 2, 'reserva_espacio', 1, 1, 'Alta',
   '[{"campo": "id_reserva", "antes": null, "despues": 1}, {"campo": "id_espacio", "antes": null, "despues": 1}]', NULL),
  (3, '2026-11-01 10:35:00.000', 2, 'pago', 1, 1, 'Alta',
   '[{"campo": "nro_ticket", "antes": null, "despues": "0001-00001234"},
     {"campo": "fecha", "antes": null, "despues": "2026-11-01T10:35:00"},
     {"campo": "concepto", "antes": null, "despues": "Seña"}]', 'Pago registrado: Seña'),
  (4, '2026-11-01 10:35:00.000', 2, 'detalle_pago', 1, 1, 'Alta',
   '[{"campo": "id_pago", "antes": null, "despues": 1}, {"campo": "id_tipo_pago", "antes": null, "despues": 1},
     {"campo": "monto", "antes": null, "despues": 100000.00}]', 'Pago registrado: Seña'),
  (5, '2026-11-01 10:35:00.000', 2, 'detalle_pago', 2, 1, 'Alta',
   '[{"campo": "id_pago", "antes": null, "despues": 1}, {"campo": "id_tipo_pago", "antes": null, "despues": 2},
     {"campo": "monto", "antes": null, "despues": 75000.00}]', 'Pago registrado: Seña'),
  (6, '2026-11-01 10:35:00.000', 2, 'reserva', 1, 1, 'Modificacion',
   '[{"campo": "estado", "antes": "Pendiente", "despues": "Confirmada"}]', 'Pago registrado: Seña');
