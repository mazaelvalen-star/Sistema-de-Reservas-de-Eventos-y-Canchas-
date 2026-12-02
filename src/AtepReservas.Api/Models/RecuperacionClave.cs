namespace AtepReservas.Api.Models;

/// <summary>
/// RN29: un código para recuperar la clave olvidada, que se manda al email del empleado. No se
/// guarda el código sino su hash. Vence, admite pocos intentos y sirve una sola vez.
/// </summary>
public class RecuperacionClave
{
    public int IdRecuperacion { get; set; }
    public int IdUsuario { get; set; }
    public string CodigoHash { get; set; } = string.Empty;
    public DateTime FechaSolicitud { get; set; }
    public DateTime Vence { get; set; }
    public int Intentos { get; set; }
    public bool Usado { get; set; }

    public Usuario Usuario { get; set; } = null!;
}
