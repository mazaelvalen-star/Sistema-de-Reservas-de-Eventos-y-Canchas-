using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AtepReservas.Api.Seguridad;

/// <summary>Los datos que viajan adentro del token (los "claims").</summary>
public static class Reclamos
{
    public const string Usuario = "sub";       // id_usuario
    public const string Nombre = "name";       // nombre_usuario
    public const string Perfil = "perfil";
}

/// <summary>
/// Arma el token JWT que devuelve el login. Va firmado con la clave de la API, así nadie puede
/// cambiarle el usuario sin que la firma deje de coincidir. No lleva los permisos: esos se leen
/// de la base en cada pedido (AccesoService), para que un cambio de perfil valga en el momento.
/// </summary>
public class GeneradorDeToken
{
    private readonly OpcionesJwt _opciones;
    private readonly SymmetricSecurityKey _clave;

    public GeneradorDeToken(IOptions<OpcionesJwt> opciones, ClaveJwt clave)
    {
        _opciones = opciones.Value;
        _clave = clave.Clave;
    }

    public (string Token, DateTime Expira) Crear(int idUsuario, string nombreUsuario, string perfil)
    {
        var expira = DateTime.UtcNow.AddHours(_opciones.HorasDeValidez);
        var descripcion = new SecurityTokenDescriptor
        {
            Issuer = _opciones.Emisor,
            Audience = _opciones.Audiencia,
            Expires = expira,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(Reclamos.Usuario, idUsuario.ToString()),
                new Claim(Reclamos.Nombre, nombreUsuario),
                new Claim(Reclamos.Perfil, perfil),
            }),
            SigningCredentials = new SigningCredentials(_clave, SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(descripcion), expira);
    }
}
