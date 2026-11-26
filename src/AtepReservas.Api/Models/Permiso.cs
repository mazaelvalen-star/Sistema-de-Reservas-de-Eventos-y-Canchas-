namespace AtepReservas.Api.Models;

/// <summary>Algo que el sistema deja hacer solo a algunos perfiles. El código es el que pide la API.</summary>
public class Permiso
{
    public int IdPermiso { get; set; }
    public string Codigo { get; set; } = string.Empty;   // ej.: TARIFAS_GESTIONAR (ver Seguridad/Permisos.cs)
    public string Descripcion { get; set; } = string.Empty;
}
