namespace AtepReservas.Api.Models;

/// <summary>
/// Dirección de un cliente o de un empleado. Es de una sola persona (S6). Desde el DER v9 dice de
/// quién es: TipoTitular (el campo enumerado) y el id de esa persona en IdCliente o en IdEmpleado.
/// </summary>
public class Domicilio
{
    public int IdDomicilio { get; set; }
    public TipoTitular TipoTitular { get; set; }
    public int? IdCliente { get; set; }                  // cargado si es de un cliente
    public int? IdEmpleado { get; set; }                 // cargado si es de un empleado
    public string Calle { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;   // texto: puede ser "S/N"
    public string? PisoDepto { get; set; }
    public string? Barrio { get; set; }
    public string Localidad { get; set; } = string.Empty;
    public string? CodigoPostal { get; set; }
}
