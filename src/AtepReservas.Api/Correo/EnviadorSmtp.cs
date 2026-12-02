using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace AtepReservas.Api.Correo;

/// <summary>
/// Manda el correo de verdad, por SMTP, con la cuenta de la sección "Correo". Con Gmail hace falta
/// una «contraseña de aplicación» de la cuenta, no la clave común.
/// SmtpClient viene con .NET: alcanza para mandar un texto con STARTTLS, sin agregar paquetes.
/// </summary>
public class EnviadorSmtp : IEnviadorDeCorreo
{
    private readonly OpcionesCorreo _opciones;

    public EnviadorSmtp(IOptions<OpcionesCorreo> opciones)
    {
        _opciones = opciones.Value;
    }

    public async Task EnviarAsync(string para, string asunto, string cuerpo)
    {
        // Con Gmail, el remitente tiene que ser la misma cuenta: "Complejo ATEP <cuenta@gmail.com>".
        using var mensaje = new MailMessage
        {
            From = new MailAddress(_opciones.Remitente),
            Subject = asunto,
            Body = cuerpo,
            IsBodyHtml = false,
        };
        mensaje.To.Add(para);

        using var cliente = new SmtpClient(_opciones.Servidor, _opciones.Puerto)
        {
            EnableSsl = _opciones.UsarSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrEmpty(_opciones.Usuario))
            cliente.Credentials = new NetworkCredential(_opciones.Usuario, _opciones.Clave);

        await cliente.SendMailAsync(mensaje);
    }
}
