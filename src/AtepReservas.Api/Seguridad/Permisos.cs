namespace AtepReservas.Api.Seguridad;

/// <summary>
/// RN19: los códigos de los permisos. Son los mismos de la tabla permiso (02_datos_iniciales.sql)
/// y cada uno es una política de autorización con su mismo nombre:
///   [Authorize(Policy = Permisos.TarifasGestionar)]
/// Consultar no pide permiso: alcanza con haber iniciado sesión (RN25).
/// SUPUESTO C18: el reparto de permisos entre perfiles (02_datos_iniciales.sql) es del equipo;
/// el complejo no dijo quién puede hacer qué. Se cambia desde PUT /api/perfiles/{id}/permisos.
/// </summary>
public static class Permisos
{
    public const string ClientesGestionar = "CLIENTES_GESTIONAR";
    public const string ReservasGestionar = "RESERVAS_GESTIONAR";      // reservas y turnos fijos
    public const string PagosRegistrar = "PAGOS_REGISTRAR";
    public const string TarifasGestionar = "TARIFAS_GESTIONAR";        // RN12
    public const string EspaciosGestionar = "ESPACIOS_GESTIONAR";
    public const string MediosPagoGestionar = "MEDIOS_PAGO_GESTIONAR";
    public const string UsuariosGestionar = "USUARIOS_GESTIONAR";      // empleados, usuarios y perfiles
    public const string EventosOficiales = "EVENTOS_OFICIALES";        // RN33: reservas sin cargo del gremio
    public const string HistorialConsultar = "HISTORIAL_CONSULTAR";    // RN31: el historial de todo el sistema

    public static readonly string[] Todos =
    {
        ClientesGestionar, ReservasGestionar, PagosRegistrar, TarifasGestionar,
        EspaciosGestionar, MediosPagoGestionar, UsuariosGestionar, EventosOficiales, HistorialConsultar,
    };
}
