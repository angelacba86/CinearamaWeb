using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace CineramaWebApp.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<bool> EnviarBoletoAsync(
            string destinatario,
            string nombreCliente,
            string codigoTicket,
            string pelicula,
            string rutaFisicaPdf)
        {
            if (string.IsNullOrWhiteSpace(destinatario))
                return false;

            var smtpSection = _configuration.GetSection("SmtpSettings");
            bool habilitado = smtpSection.GetValue<bool>("Enabled");
            string? host = smtpSection["Host"];
            int port = smtpSection.GetValue<int>("Port", 587);
            string? user = smtpSection["Username"];
            string? pass = smtpSection["Password"];
            string fromEmail = !string.IsNullOrWhiteSpace(smtpSection["FromEmail"]) ? smtpSection["FromEmail"]! : (user ?? "boletos@cinerama.com.pe");
            string fromName = smtpSection["FromName"] ?? "Cinerama Perú";

            if (!habilitado || string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            {
                _logger.LogInformation("SMTP deshabilitado o sin credenciales configuradas. Boleto {CodigoTicket} listo para descarga directa.", codigoTicket);
                return false;
            }

            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(fromName, fromEmail));
                message.To.Add(new MailboxAddress(nombreCliente, destinatario));
                message.Subject = $"🎟️ Tu boleto digital Cinerama - {pelicula} ({codigoTicket})";

                var bodyBuilder = new BodyBuilder
                {
                    HtmlBody = $@"
                        <div style='font-family: Arial, sans-serif; max-width: 600px; margin: auto; border: 1px solid #ddd; border-radius: 8px; overflow: hidden;'>
                            <div style='background-color: #b71c1c; color: #fff; padding: 20px; text-align: center;'>
                                <h2 style='margin:0;'>🎬 CINERAMA PERÚ</h2>
                                <p style='margin:5px 0 0;'>Confirmación de Compra Digital (Política Cero Papel)</p>
                            </div>
                            <div style='padding: 20px; color: #333;'>
                                <p>Hola <strong>{nombreCliente}</strong>,</p>
                                <p>¡Gracias por tu compra! Adjunto encontrarás tu boleto digital en formato PDF con código QR para <strong>{pelicula}</strong>.</p>
                                <p><strong>Código de Ticket:</strong> {codigoTicket}</p>
                                <p style='font-size: 12px; color: #666;'>Presenta el código QR de tu PDF desde tu celular al ingresar a la sala.</p>
                            </div>
                        </div>"
                };

                if (!string.IsNullOrWhiteSpace(rutaFisicaPdf) && File.Exists(rutaFisicaPdf))
                {
                    await bodyBuilder.Attachments.AddAsync(rutaFisicaPdf);
                }

                message.Body = bodyBuilder.ToMessageBody();

                using var client = new SmtpClient();
                await client.ConnectAsync(host, port, SecureSocketOptions.StartTls);
                await client.AuthenticateAsync(user, pass);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo enviar el correo del boleto {CodigoTicket} a {Destinatario}.", codigoTicket, destinatario);
                return false;
            }
        }
    }
}
