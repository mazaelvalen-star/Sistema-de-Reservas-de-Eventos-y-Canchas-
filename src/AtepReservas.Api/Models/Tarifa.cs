namespace AtepReservas.Api.Models;

/// <summary>
/// Precio de un espacio para una condición (afiliado o no). Hay uno vigente por espacio y
/// condición (S3). RN27: cuando cambia, el anterior no se pisa: se le pone FechaHasta y se
/// agrega uno nuevo, así queda el historial. En las canchas, el monto es el precio de una hora (RN07).
/// </summary>
public class Tarifa
{
    public int IdTarifa { get; set; }
    public int IdEspacio { get; set; }
    public int IdUsuarioRegistro { get; set; }       // RN25: quién cargó el precio
    public CondicionTarifaria Condicion { get; set; }
    public decimal Monto { get; set; }
    public DateOnly FechaDesde { get; set; }         // primer día en que vale
    public DateOnly? FechaHasta { get; set; }        // último día en que valió; null = vigente

    public bool Vigente => FechaHasta is null;       // calculado, no es columna

    // "= null!" le avisa al compilador que EF la va a completar: no es null cuando se usa.
    public Espacio Espacio { get; set; } = null!;
    public Usuario UsuarioRegistro { get; set; } = null!;
}
