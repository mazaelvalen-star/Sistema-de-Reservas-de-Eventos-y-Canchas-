using System.ComponentModel.DataAnnotations;

namespace AtepReservas.Api.DTOs;

/// <summary>El domicilio de un cliente o de un empleado, como sale en el JSON.</summary>
public record DomicilioDto(string Calle, string Numero, string? PisoDepto, string? Barrio, string Localidad,
    string? CodigoPostal);

/// <summary>
/// Lo que devuelve la API cuando se consulta un cliente. Activo en false = dado de baja (RN11).
/// FechaAlta y RegistradoPor: cuándo se dio de alta y qué usuario lo registró (cátedra, 01/12/2026).
/// </summary>
public record ClienteDto(int IdCliente, string Dni, string Nombre, string Apellido, string Telefono,
    string? Email, bool EsAfiliado, string? NroAfiliado, bool Activo, DateTime FechaAlta, string RegistradoPor,
    DomicilioDto Domicilio);

/// <summary>El domicilio que se manda adentro de un cliente o de un empleado (POST y PUT).</summary>
public class DomicilioGuardarDto
{
    [Required(ErrorMessage = "La calle es obligatoria.")]
    [StringLength(80, ErrorMessage = "La calle tiene como mucho 80 caracteres.")]
    [RegularExpression(Patron.TextoCorto, ErrorMessage = "La calle: " + Patron.MensajeTextoCorto)]
    public string Calle { get; set; } = string.Empty;

    // Texto y no número: hay domicilios "S/N" o "1250 bis". Pero solo eso: números, bis o S/N.
    [Required(ErrorMessage = "El número es obligatorio (si no tiene, poné S/N).")]
    [StringLength(10, ErrorMessage = "El número tiene como mucho 10 caracteres.")]
    [RegularExpression(Patron.NumeroDePuerta, ErrorMessage = Patron.MensajeNumeroDePuerta)]
    public string Numero { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "El piso y departamento tienen como mucho 20 caracteres.")]
    [RegularExpression(Patron.PisoDepto, ErrorMessage = Patron.MensajePisoDepto)]
    public string? PisoDepto { get; set; }

    [StringLength(60, ErrorMessage = "El barrio tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.TextoCorto, ErrorMessage = "El barrio: " + Patron.MensajeTextoCorto)]
    public string? Barrio { get; set; }

    [Required(ErrorMessage = "La localidad es obligatoria.")]
    [StringLength(60, ErrorMessage = "La localidad tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.TextoCorto, ErrorMessage = "La localidad: " + Patron.MensajeTextoCorto)]
    public string Localidad { get; set; } = string.Empty;

    [StringLength(10)]
    [RegularExpression(Patron.CodigoPostal, ErrorMessage = Patron.MensajeCodigoPostal)]
    public string? CodigoPostal { get; set; }
}

/// <summary>Lo que se manda para crear (POST) o modificar (PUT) un cliente, con su domicilio adentro.</summary>
public class ClienteGuardarDto
{
    // La expresión regular es la misma que el CHECK ck_cliente_dni de la base.
    [Required(ErrorMessage = "El DNI es obligatorio.")]
    [RegularExpression(Patron.Dni, ErrorMessage = Patron.MensajeDni)]
    public string Dni { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(60, ErrorMessage = "El nombre tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.Persona, ErrorMessage = Patron.MensajeNombre)]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(60, ErrorMessage = "El apellido tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.Persona, ErrorMessage = Patron.MensajeApellido)]
    public string Apellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "El teléfono es obligatorio.")]
    [RegularExpression(Patron.Telefono, ErrorMessage = Patron.MensajeTelefono)]
    public string Telefono { get; set; } = string.Empty;

    [StringLength(120, ErrorMessage = "El email tiene como mucho 120 caracteres.")]
    [RegularExpression(Patron.Email, ErrorMessage = Patron.MensajeEmail)]
    public string? Email { get; set; }

    public bool EsAfiliado { get; set; }

    // Obligatorio solo si EsAfiliado (RN08). Como depende de otro campo, no alcanza con un
    // atributo: lo valida ClienteService. Si el cliente no es afiliado, no se guarda.
    [StringLength(20, ErrorMessage = "El número de afiliado tiene como mucho 20 caracteres.")]
    [RegularExpression(Patron.NroAfiliado, ErrorMessage = Patron.MensajeNroAfiliado)]
    public string? NroAfiliado { get; set; }

    // SUPUESTO C8: el domicilio es obligatorio, porque en el DER cada cliente tiene uno.
    // [ApiController] valida también los campos de adentro (calle, número, localidad).
    [Required(ErrorMessage = "Falta el domicilio del cliente.")]
    public DomicilioGuardarDto? Domicilio { get; set; }

    /// <summary>
    /// RN11: en el PUT, false lo da de baja (igual que DELETE) y true lo vuelve a dar de alta. En el
    /// POST no se usa: un cliente nuevo siempre está activo.
    /// </summary>
    public bool Activo { get; set; } = true;
}
