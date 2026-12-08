using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AtepReservas.Api.Errors;

/// <summary>
/// La respuesta 400 cuando los datos vienen mal cargados. [ApiController] la arma sola, pero con
/// mensajes en inglés cuando el JSON no se puede leer: por ejemplo, si en "cantidadInvitados" llega
/// "cuarenta" en vez de un número. Acá se traducen, campo por campo, para que la pantalla los
/// muestre al lado de cada campo (corrección de la cátedra: los campos numéricos no aceptan texto).
/// </summary>
public static class ErroresDeDatos
{
    public static IActionResult Responder(ActionContext contexto)
    {
        var errores = new Dictionary<string, string[]>();
        var hayErroresDeJson = contexto.ModelState.Keys.Any(k => k.StartsWith('$'));

        foreach (var (clave, entrada) in contexto.ModelState)
        {
            if (entrada.Errors.Count == 0)
                continue;

            // Un valor que el JSON no pudo convertir: "$.cantidadInvitados", "$.detalles[0].monto".
            if (clave.StartsWith('$'))
            {
                var campo = clave.TrimStart('$', '.');
                errores[campo.Length == 0 ? "cuerpo" : campo] = new[] { DeJson(campo, Texto(entrada.Errors[0])) };
                continue;
            }

            // Si el JSON no se pudo leer, ASP.NET agrega además "The dto field is required.": sobra.
            if (hayErroresDeJson && !clave.Contains('.') && entrada.Errors.All(e => Texto(e).EndsWith("field is required.")))
                continue;

            errores[ComoEnElJson(clave)] = entrada.Errors.Select(e => Traducir(Texto(e))).ToArray();
        }

        var problema = new ValidationProblemDetails(errores)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Hay datos mal cargados",
            Detail = "Revisá los datos marcados.",
        };
        problema.Extensions["regla"] = "DATOS";
        return new BadRequestObjectResult(problema) { ContentTypes = { "application/problem+json" } };
    }

    /// <summary>
    /// El nombre del campo como viaja en el JSON, para que la pantalla lo encuentre:
    /// "Domicilio.Calle" → "domicilio.calle", "Detalles[0].Monto" → "detalles[0].monto".
    /// </summary>
    private static string ComoEnElJson(string clave) =>
        string.Join('.', clave.Split('.').Select(parte => parte.Length == 0 ? parte : char.ToLowerInvariant(parte[0]) + parte[1..]));

    private static string Texto(ModelError error) =>
        string.IsNullOrEmpty(error.ErrorMessage) ? error.Exception?.Message ?? "" : error.ErrorMessage;

    /// <summary>El mensaje para un valor que no es del tipo que espera el campo.</summary>
    private static string DeJson(string campo, string mensaje)
    {
        var nombre = campo.Length == 0 ? "El pedido" : $"«{campo}»";
        if (Regex.IsMatch(mensaje, @"System\.(Int16|Int32|Int64|Decimal|Double|Single|Byte)"))
            return $"{nombre} tiene que ser un número, sin letras ni otros caracteres.";
        if (mensaje.Contains("System.Boolean"))
            return $"{nombre} tiene que ser sí o no (true o false).";
        if (Regex.IsMatch(mensaje, @"System\.(DateTime|DateOnly|TimeOnly)"))
            return $"{nombre} tiene que ser una fecha y hora válida, como 2027-04-10T21:00:00.";
        if (mensaje.Contains("System.String"))
            return $"{nombre} tiene que ser un texto.";
        if (mensaje.Contains("could not be converted"))
            return $"{nombre} no es un valor válido.";
        return "El pedido no es un JSON válido.";
    }

    /// <summary>Los mensajes que ASP.NET escribe solo, cuando un atributo no tiene el suyo.</summary>
    private static string Traducir(string mensaje)
    {
        var m = Regex.Match(mensaje, @"^The value '(?<valor>.*)' is not valid for (?<campo>.+)\.$");
        if (m.Success)
            return $"«{m.Groups["valor"].Value}» no es un valor válido para {m.Groups["campo"].Value}.";
        m = Regex.Match(mensaje, @"^The value '(?<valor>.*)' is invalid\.$");
        if (m.Success)
            return $"«{m.Groups["valor"].Value}» no es un valor válido.";
        m = Regex.Match(mensaje, @"^The (?<campo>.+) field is required\.$");
        if (m.Success)
            return $"Falta {m.Groups["campo"].Value}.";
        m = Regex.Match(mensaje, @"^The field (?<campo>.+) must be a string .*maximum length of (?<max>\d+)\.$");
        if (m.Success)
            return $"{m.Groups["campo"].Value} tiene como mucho {m.Groups["max"].Value} caracteres.";
        return mensaje;
    }
}
