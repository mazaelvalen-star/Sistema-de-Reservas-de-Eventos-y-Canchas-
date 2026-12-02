namespace AtepReservas.Api.Models;

// Los enums se guardan en MySQL como texto ("Salon", "Pendiente"...), no como número,
// así la base se entiende sola y coincide con los CHECK de 01_esquema.sql.
// Si agregan un valor acá, agréguenlo también en el CHECK de la tabla.

public enum TipoEspacio { Salon, Quincho, Cantina, Cancha }

public enum CondicionTarifaria { Afiliado, NoAfiliado }

public enum EstadoReserva { Pendiente, Confirmada, Cancelada, Vencida }

/// <summary>De quién es un domicilio (DER v9): el campo enumerado de la tabla domicilio.</summary>
public enum TipoTitular { Cliente, Empleado }

/// <summary>RN31: qué pasó con un registro, en el historial de cambios.</summary>
public enum AccionHistorial { Alta, Modificacion, Baja }
