namespace AtepReservas.Api.Correo;

/// <summary>
/// Sección "Correo" de appsettings.json: la cuenta con la que la API manda los códigos para
/// recuperar la clave (RN29). La clave de la cuenta no va en el repositorio (RNF04): se carga con
///   dotnet user-secrets set "Correo:Clave" "..."
/// Si no hay Servidor, los correos no salen: se guardan como archivos en CarpetaDePrueba, para
/// poder probar sin una cuenta (ver src/README.md).
/// </summary>
public class OpcionesCorreo
{
    /// <summary>Por ejemplo smtp.gmail.com. Vacío = no se manda nada: se guarda en CarpetaDePrueba.</summary>
    public string? Servidor { get; set; }

    public int Puerto { get; set; } = 587;

    /// <summary>STARTTLS: la conexión con el servidor va cifrada.</summary>
    public bool UsarSsl { get; set; } = true;

    public string? Usuario { get; set; }
    public string? Clave { get; set; }

    /// <summary>El remitente que ve quien recibe el correo.</summary>
    public string Remitente { get; set; } = "Reservas del Complejo ATEP <no-responder@complejo-atep.local>";

    /// <summary>Dónde quedan los correos cuando no hay servidor, relativa a la carpeta de la API.</summary>
    public string CarpetaDePrueba { get; set; } = "correos-de-prueba";
}
