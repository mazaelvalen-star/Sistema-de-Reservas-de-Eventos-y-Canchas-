using Microsoft.IdentityModel.Tokens;

namespace AtepReservas.Api.Seguridad;

/// <summary>Sección "Jwt" de appsettings.json: cómo se arma el token que devuelve el login.</summary>
public class OpcionesJwt
{
    public string Emisor { get; set; } = "AtepReservas";
    public string Audiencia { get; set; } = "AtepReservas";

    /// <summary>Cuánto dura una sesión: un turno de trabajo.</summary>
    public int HorasDeValidez { get; set; } = 8;

    /// <summary>
    /// La clave con que se firman los tokens. No va en el repositorio (RNF04): se carga con
    ///   dotnet user-secrets set "Jwt:Clave" "una frase larga de al menos 32 caracteres"
    /// En desarrollo, si falta, la API inventa una cada vez que arranca (ver Program.cs).
    /// </summary>
    public string? Clave { get; set; }
}

/// <summary>La clave ya armada. Es la misma para firmar los tokens y para validarlos.</summary>
public record ClaveJwt(SymmetricSecurityKey Clave);
