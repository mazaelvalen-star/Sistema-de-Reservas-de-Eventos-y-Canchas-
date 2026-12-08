using System.Globalization;

namespace AtepReservas.Api.Services;

/// <summary>Cómo se escriben los montos en los mensajes: en pesos y con el formato de Argentina.</summary>
public static class Formato
{
    private static readonly CultureInfo Argentina = CultureInfo.GetCultureInfo("es-AR");

    /// <summary>350000 → "$350.000"; 1500.5 → "$1.500,50".</summary>
    public static string Pesos(decimal monto) =>
        "$" + monto.ToString(decimal.Round(monto) == monto ? "N0" : "N2", Argentina);
}
