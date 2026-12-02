namespace AtepReservas.Api.Correo;

/// <summary>Manda un correo. Hay dos formas: por SMTP (EnviadorSmtp) o a una carpeta (EnviadorACarpeta).</summary>
public interface IEnviadorDeCorreo
{
    Task EnviarAsync(string para, string asunto, string cuerpo);
}
