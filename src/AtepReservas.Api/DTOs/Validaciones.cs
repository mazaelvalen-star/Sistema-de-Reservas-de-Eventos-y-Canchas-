using System.Text;
using System.Text.RegularExpressions;

namespace AtepReservas.Api.DTOs;

/// <summary>
/// Corrección de la cátedra (01/12/2026): validar los campos numéricos y los caracteres. Acá están
/// las expresiones regulares que usan los DTOs con [RegularExpression], todas juntas para que sean
/// las mismas en todo el sistema. Las pantallas usan las mismas (frontend/src/validacion.js) y la
/// base tiene sus CHECK (database/01_esquema.sql): si alguien llama a la API sin pasar por las
/// pantallas, la API lo frena; y si la API tuviera un error, lo frena la base.
///
/// Se usa [0-9] y no \d porque \d también acepta dígitos de otros alfabetos (por ejemplo, ٣).
/// \p{L} es cualquier letra, con tilde o sin ella (á, ñ, ü); \p{M} son las tildes que vienen
/// sueltas, pegadas a la letra anterior.
/// </summary>
public static class Patron
{
    // ---------------------------------------------------------------- solo números

    public const string Dni = "^[0-9]{7,8}$";
    public const string MensajeDni = "El DNI lleva solo números: 7 u 8, sin puntos ni espacios.";

    public const string Telefono = "^[0-9]{7,15}$";
    public const string MensajeTelefono =
        "El teléfono lleva solo números, con la característica: entre 7 y 15, sin espacios ni guiones.";

    public const string Ticket = "^[0-9]{1,8}(-[0-9]{1,8})?$";
    public const string MensajeTicket = "El número de ticket lleva solo números, por ejemplo 5091 o 0001-00005091.";

    public const string Codigo = "^[0-9]{6}$";
    public const string MensajeCodigo = "El código son los 6 números que llegaron por email.";

    // ---------------------------------------------------------------- letras

    /// <summary>Nombre y apellido: letras, espacios, apóstrofo (D'Angelo), punto y guion (Pérez-Gómez).</summary>
    public const string Persona = @"^\s*\p{L}[\p{L}\p{M} '’.\-]*$";
    public const string MensajeNombre = "El nombre lleva solo letras (puede tener espacios, apóstrofo, punto o guion).";
    public const string MensajeApellido = "El apellido lleva solo letras (puede tener espacios, apóstrofo, punto o guion).";

    /// <summary>Un cargo: como un nombre, y además coma y barra (Jefe/a).</summary>
    public const string Cargo = @"^\s*\p{L}[\p{L}\p{M} '’.,/\-]*$";
    public const string MensajeCargo = "El cargo lleva solo letras (puede tener espacios, punto, coma, barra o guion).";

    // ---------------------------------------------------------------- letras y números

    /// <summary>Calle, barrio, localidad y nombres de cosas: letras, números y signos comunes.</summary>
    public const string TextoCorto = @"^\s*[\p{L}0-9][\p{L}\p{M}0-9 '’.,°º/()\-]*$";
    public const string MensajeTextoCorto = "Usá letras, números y signos comunes (punto, coma, guion, barra, °).";

    /// <summary>Número de puerta: hasta 6 números, «bis» o S/N.</summary>
    public const string NumeroDePuerta = @"^\s*([0-9]{1,6}(\s?[Bb][Ii][Ss])?|[Ss]\s?/\s?[Nn])\s*$";
    public const string MensajeNumeroDePuerta = "El número de la puerta lleva solo números (o S/N si no tiene).";

    public const string PisoDepto = @"^\s*[\p{L}0-9][\p{L}\p{M}0-9 °º.\-/]*$";
    public const string MensajePisoDepto = "El piso y departamento llevan letras y números, por ejemplo «2° B».";

    /// <summary>Código postal de 4 números (4000) o el CPA de 8 caracteres (T4000ABC).</summary>
    public const string CodigoPostal = "^\\s*([0-9]{4}|[A-Za-z][0-9]{4}[A-Za-z]{3})\\s*$";
    public const string MensajeCodigoPostal = "El código postal son 4 números (4000) o el CPA de 8 caracteres (T4000ABC).";

    public const string NroAfiliado = @"^\s*[A-Za-z0-9]+([/\-][A-Za-z0-9]+)*\s*$";
    public const string MensajeNroAfiliado = "El número de afiliado lleva letras y números, separados como mucho por guiones o barras.";

    public const string Email = @"^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$";
    public const string MensajeEmail = "El email no tiene un formato válido (por ejemplo, nombre@gmail.com).";

    // ---------------------------------------------------------------- texto libre

    /// <summary>
    /// Descripciones, pedidos de armado y motivos: cualquier texto, menos caracteres de control y
    /// los signos &lt; y &gt;, que no tienen nada que hacer en estos datos.
    /// </summary>
    public const string TextoLibre = @"^[^\x00-\x08\x0B\x0C\x0E-\x1F\x7F<>]*$";
    public const string MensajeTextoLibre = "El texto tiene caracteres que no se aceptan (por ejemplo, < o >).";
}

/// <summary>Cómo se guarda cada texto, después de validarlo.</summary>
public static class Texto
{
    private static readonly Regex Espacios = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Sin espacios al principio ni al final, sin espacios repetidos en el medio, con las tildes
    /// pegadas a su letra (forma NFC) y el apóstrofo tipográfico (’) como uno común ('). Así
    /// «  María   José » se guarda «María José» y pasa el CHECK de la base.
    /// </summary>
    public static string Limpio(string texto) =>
        Espacios.Replace(texto.Normalize(NormalizationForm.FormC), " ").Trim().Replace('’', '\'');

    /// <summary>Igual que Limpio, pero un texto vacío o con solo espacios se guarda como NULL.</summary>
    public static string? LimpioONull(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : Limpio(texto);

    /// <summary>«s/n», «S / N» → «S/N»; «1250BIS» → «1250 bis».</summary>
    public static string NumeroDePuerta(string numero)
    {
        var limpio = Limpio(numero).Replace(" ", "");
        if (limpio.Equals("S/N", StringComparison.OrdinalIgnoreCase))
            return "S/N";
        return limpio.EndsWith("bis", StringComparison.OrdinalIgnoreCase) ? $"{limpio[..^3]} bis" : limpio;
    }
}

/// <summary>
/// Un monto con como mucho dos decimales (centavos): la base guarda DECIMAL(12,2) y redondearía
/// sin avisar un 1000.555.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class DosDecimalesAttribute : System.ComponentModel.DataAnnotations.ValidationAttribute
{
    public DosDecimalesAttribute() : base("El monto lleva como mucho dos decimales (los centavos).") { }

    public override bool IsValid(object? valor) => valor is not decimal monto || decimal.Round(monto, 2) == monto;
}
