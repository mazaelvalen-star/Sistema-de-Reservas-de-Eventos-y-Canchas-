using AtepReservas.Api.Models;

namespace AtepReservas.Api.Services;

/// <summary>
/// RN15: cuánto hay que dejar de seña, como mínimo, para confirmar una reserva. Cuánto deja cada
/// cliente lo decide él, siempre que llegue a este mínimo.
/// Está aparte de CalculoDeReserva, que calcula el precio: la seña depende de los espacios y no
/// de las horas ni de la condición del cliente.
/// </summary>
public static class CalculoDeSenia
{
    /// <summary>
    /// RN15 (29/11/2026): la seña mínima no es la misma para todos: depende del valor del espacio,
    /// y cada espacio tiene la suya (espacio.senia_minima). RN20: las canchas no llevan seña.
    /// SUPUESTO C19: si la reserva junta varios espacios con seña (por ejemplo, el salón y un
    /// quincho), la mínima es la suma de las de cada uno, porque «la seña se calcula con todo» (C9).
    /// Nunca es más que el total: si la reserva costara menos, alcanza con pagarla entera.
    /// Ej.: salón con seña mínima de $50.000 → hay que dejar al menos $50.000.
    /// </summary>
    public static decimal Minima(IEnumerable<Espacio> espacios, decimal montoTotal)
    {
        var suma = espacios
            .Where(e => e.Tipo != TipoEspacio.Cancha)
            .Sum(e => e.SeniaMinima ?? 0);
        return Math.Min(montoTotal, suma);
    }
}
