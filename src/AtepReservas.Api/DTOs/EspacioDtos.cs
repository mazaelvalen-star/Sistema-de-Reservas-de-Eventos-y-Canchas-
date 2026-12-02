using System.ComponentModel.DataAnnotations;
using AtepReservas.Api.Models;

namespace AtepReservas.Api.DTOs;

// DTO = la forma de los datos que viajan en el JSON. Se separan de las entidades
// para no exponer navegaciones ni columnas internas, y para validar lo que llega.

/// <summary>
/// Lo que devuelve la API cuando se consulta un espacio. SeniaMinima es lo mínimo que hay que
/// dejar de seña para reservarlo (RN15); null en las canchas, que no llevan seña (RN20).
/// </summary>
public record EspacioDto(int IdEspacio, string Nombre, TipoEspacio Tipo, string? Descripcion,
    int Capacidad, bool Habilitado, decimal? SeniaMinima);

/// <summary>Lo que se manda para crear (POST) o modificar (PUT) un espacio.</summary>
public class EspacioGuardarDto
{
    // Los atributos validan solos: si algo no se cumple, [ApiController] responde 400
    // y el método del controller ni se ejecuta.
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(60, ErrorMessage = "El nombre tiene como mucho 60 caracteres.")]
    [RegularExpression(Patron.TextoCorto, ErrorMessage = "El nombre: " + Patron.MensajeTextoCorto)]
    public string Nombre { get; set; } = string.Empty;

    // Nullable + [Required]: si el JSON no trae "tipo", da 400. Sin el "?",
    // un JSON sin tipo pasaría como Salon (el valor 0 del enum) sin avisar.
    [Required(ErrorMessage = "El tipo es obligatorio: Salon, Quincho, Cantina o Cancha.")]
    public TipoEspacio? Tipo { get; set; }

    [StringLength(300, ErrorMessage = "La descripción tiene como mucho 300 caracteres.")]
    [RegularExpression(Patron.TextoLibre, ErrorMessage = "La descripción: " + Patron.MensajeTextoLibre)]
    public string? Descripcion { get; set; }

    [Range(1, 5000, ErrorMessage = "La capacidad tiene que estar entre 1 y 5000.")]
    public int Capacidad { get; set; }

    public bool Habilitado { get; set; } = true;

    /// <summary>
    /// RN15 (29/11/2026): la seña mínima de este espacio, que depende de su valor. Obligatoria en
    /// el salón, los quinchos y la cantina; las canchas no llevan (RN20).
    /// </summary>
    [Range(1, 100_000_000, ErrorMessage = "La seña mínima tiene que ser mayor a 0.")]
    [DosDecimales]
    public decimal? SeniaMinima { get; set; }
}
