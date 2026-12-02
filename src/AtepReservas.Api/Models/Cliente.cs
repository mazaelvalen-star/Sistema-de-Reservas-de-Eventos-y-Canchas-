namespace AtepReservas.Api.Models;

/// <summary>
/// Quien reserva. No se borra: se da de baja (Activo en false) y conserva sus reservas (RN11).
/// Guarda cuándo se dio de alta y qué usuario lo registró (corrección de la cátedra, 01/12/2026).
/// </summary>
public class Cliente
{
    public int IdCliente { get; set; }
    public string Dni { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string? Email { get; set; }
    public bool EsAfiliado { get; set; }          // S4
    public string? NroAfiliado { get; set; }     // obligatorio si EsAfiliado (RN08)
    public bool Activo { get; set; } = true;     // RN11: dado de baja, no se le registran reservas
    public DateTime FechaAlta { get; set; }
    public int IdUsuarioAlta { get; set; }       // el usuario responsable del alta (RN25)

    // Uno a uno: la clave foránea está en DOMICILIO (domicilio.id_cliente), desde el DER v9.
    public Domicilio Domicilio { get; set; } = null!;
    public Usuario UsuarioAlta { get; set; } = null!;
    public List<Reserva> Reservas { get; set; } = new();
}
