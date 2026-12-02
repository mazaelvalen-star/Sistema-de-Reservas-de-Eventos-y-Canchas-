namespace AtepReservas.Api.Seguridad;

/// <summary>
/// Sección "Seguridad" de appsettings.json: los límites contra quien intenta adivinar una clave o
/// un código de recuperación. Se pueden ajustar sin tocar el código.
/// </summary>
public class OpcionesSeguridad
{
    /// <summary>RN30: claves incorrectas seguidas antes de bloquear el usuario.</summary>
    public int IntentosAntesDeBloquear { get; set; } = 5;

    /// <summary>RN30: cuánto dura el bloqueo.</summary>
    public int MinutosDeBloqueo { get; set; } = 15;

    /// <summary>RN29: cuánto vale el código que llega por email.</summary>
    public int MinutosDelCodigo { get; set; } = 15;

    /// <summary>RN29: intentos para escribir bien el código; después hay que pedir otro.</summary>
    public int IntentosDelCodigo { get; set; } = 5;

    /// <summary>RN29: códigos que se pueden pedir por hora para un mismo usuario (para no llenarle el correo).</summary>
    public int CodigosPorHora { get; set; } = 3;
}
