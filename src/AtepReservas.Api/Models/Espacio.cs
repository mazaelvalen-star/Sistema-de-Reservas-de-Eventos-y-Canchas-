namespace AtepReservas.Api.Models;

/// <summary>Un lugar del complejo que se puede reservar (tabla espacio).</summary>
public class Espacio
{
    public int IdEspacio { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public TipoEspacio Tipo { get; set; }
    public string? Descripcion { get; set; }
    public int Capacidad { get; set; }
    public bool Habilitado { get; set; } = true;
    /// <summary>
    /// RN15 (29/11/2026): lo mínimo que hay que dejar de seña para reservar este espacio; depende
    /// de su valor. Null en las canchas, que no llevan seña (RN20).
    /// </summary>
    public decimal? SeniaMinima { get; set; }

    // Propiedades de navegación: no son columnas. EF Core las llena con los
    // registros relacionados cuando se le pide con Include(...).
    public List<Tarifa> Tarifas { get; set; } = new();
    public List<ReservaEspacio> Reservas { get; set; } = new();
}
