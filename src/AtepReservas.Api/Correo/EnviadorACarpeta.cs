using System.Text;
using Microsoft.Extensions.Options;

namespace AtepReservas.Api.Correo;

/// <summary>
/// Para desarrollar y probar sin una cuenta de correo: cada correo se guarda como un archivo de
/// texto en la carpeta de prueba (por defecto, correos-de-prueba/ dentro de la carpeta de la API),
/// y la consola de la API avisa dónde quedó. Git ignora esa carpeta.
/// </summary>
public class EnviadorACarpeta : IEnviadorDeCorreo
{
    private readonly string _carpeta;
    private readonly ILogger<EnviadorACarpeta> _logger;

    public EnviadorACarpeta(IOptions<OpcionesCorreo> opciones, IHostEnvironment entorno, ILogger<EnviadorACarpeta> logger)
    {
        _carpeta = Path.GetFullPath(Path.Combine(entorno.ContentRootPath, opciones.Value.CarpetaDePrueba));
        _logger = logger;
    }

    public async Task EnviarAsync(string para, string asunto, string cuerpo)
    {
        Directory.CreateDirectory(_carpeta);
        // El nombre empieza con la fecha y la hora, así el último correo es el último de la lista.
        var nombre = $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..6]}.txt";
        var ruta = Path.Combine(_carpeta, nombre);
        var texto = $"Para: {para}\nAsunto: {asunto}\n\n{cuerpo}\n";
        await File.WriteAllTextAsync(ruta, texto, new UTF8Encoding(false));
        _logger.LogWarning("No hay servidor de correo configurado: el correo para {Para} quedó en {Ruta}", para, ruta);
    }
}
