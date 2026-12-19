using System.Globalization;
using System.Net;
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
            string rutaFisicaPdf,
            string? cine = null,
            string? sala = null,
            string? fechaHora = null,
            string? asientos = null,
            decimal montoFinal = 0,
            int puntosGanados = 0,
            int saldoPuntosActual = 0)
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
            string fromName = smtpSection["FromName"] ?? "Cinerama";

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
                message.Subject = $"🎟️ Tu entrada para {pelicula} está lista ({codigoTicket})";

                string htmlBody = ConstruirHtmlPromocional(
                    nombreCliente,
                    codigoTicket,
                    pelicula,
                    cine,
                    sala,
                    fechaHora,
                    asientos,
                    montoFinal,
                    puntosGanados,
                    saldoPuntosActual);

                var bodyBuilder = new BodyBuilder
                {
                    HtmlBody = htmlBody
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

        // UI/UX REFACTOR: Plantilla HTML promocional con paleta 60-30-10, contraste WCAG AA y compatibilidad Gmail/Outlook
        private static string ConstruirHtmlPromocional(
            string nombreCliente,
            string codigoTicket,
            string pelicula,
            string? cine,
            string? sala,
            string? fechaHora,
            string? asientos,
            decimal montoFinal,
            int puntosGanados,
            int saldoPuntosActual)
        {
            string nombreEsc = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(nombreCliente) ? "Cinéfilo" : nombreCliente);
            string peliculaEsc = WebUtility.HtmlEncode(pelicula);
            string ticketEsc = WebUtility.HtmlEncode(codigoTicket);
            string cineEsc = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(cine) ? "Cinerama" : cine);
            string salaEsc = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(sala) ? "Sala asignada" : sala);
            string fechaEsc = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(fechaHora) ? "Próxima función" : fechaHora);
            string asientosEsc = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(asientos) ? "Ver PDF adjunto" : asientos);
            string montoTexto = montoFinal > 0 ? $"S/ {montoFinal.ToString("0.00", CultureInfo.InvariantCulture)}" : "Confirmado";

            int porcentajeMeta = Math.Min(100, (int)Math.Round((saldoPuntosActual * 100.0) / 100.0));
            int faltanPuntos = Math.Max(0, 100 - saldoPuntosActual);

            string bloqueFidelizacion = puntosGanados > 0
                ? $@"
                    <p style='margin:0 0 6px;font-size:15px;font-weight:700;color:#ffe082;'>
                        ★ ¡Sumaste +{puntosGanados} Puntos Cinerama con esta compra!
                    </p>
                    <p style='margin:0 0 12px;font-size:13px;line-height:1.5;color:#f1f3f5;'>
                        Tu saldo actual es <strong>{saldoPuntosActual} pts</strong>.
                        {(saldoPuntosActual >= 100
                            ? "Ya alcanzaste la meta para canjear <strong>1 Entrada 2D Gratis</strong> en tu próxima visita."
                            : $"Estás al <strong>{porcentajeMeta}%</strong> de tu próxima Entrada 2D Gratis (solo te faltan {faltanPuntos} pts).")}
                    </p>
                    <table role='presentation' width='100%' cellspacing='0' cellpadding='0' border='0' style='background-color:#16191e;border-radius:999px;overflow:hidden;'>
                        <tr>
                            <td style='width:{porcentajeMeta}%;height:8px;background-color:#f5c542;font-size:0;line-height:0;'>&nbsp;</td>
                            <td style='height:8px;font-size:0;line-height:0;'>&nbsp;</td>
                        </tr>
                    </table>"
                : @"
                    <p style='margin:0 0 6px;font-size:15px;font-weight:700;color:#ffe082;'>
                        ★ Únete a Club Cinerama y gana entradas gratis
                    </p>
                    <p style='margin:0;font-size:13px;line-height:1.5;color:#f1f3f5;'>
                        Cada entrada que compras como socio suma <strong>10 puntos</strong>. Junta <strong>100 pts</strong> para <strong>1 Entrada 2D Gratis</strong> o canjea múltiplos de 10 pts por descuentos directos en tu pago.
                    </p>";

            return $@"<!DOCTYPE html>
<html lang='es'>
<head>
  <meta charset='utf-8' />
  <meta name='viewport' content='width=device-width, initial-scale=1.0' />
  <title>Tu entrada Cinerama - {peliculaEsc}</title>
</head>
<body style='margin:0;padding:0;background-color:#16191e;font-family:Arial,Helvetica,sans-serif;color:#f1f3f5;'>
  <table role='presentation' width='100%' cellspacing='0' cellpadding='0' border='0' style='background-color:#16191e;padding:24px 12px;'>
    <tr>
      <td align='center'>
        <table role='presentation' width='600' cellspacing='0' cellpadding='0' border='0' style='max-width:600px;width:100%;background-color:#1f242d;border:1px solid #3a4250;border-radius:14px;overflow:hidden;'>

          <!-- HEADER DE MARCA -->
          <tr>
            <td style='background-color:#c82333;padding:22px 24px;text-align:center;'>
              <div style='margin-bottom:8px;'>
                <span style='display:inline-block;background-color:#16191e;color:#ffe082;font-size:11px;font-weight:700;letter-spacing:1.2px;text-transform:uppercase;padding:4px 12px;border-radius:999px;'>
                  Boleto Digital Confirmado · Cero Papel
                </span>
              </div>
              <div style='font-size:24px;font-weight:800;letter-spacing:0.5px;color:#ffffff;'>
                🎬 CINERAMA
              </div>
              <div style='font-size:13px;color:#ffffff;margin-top:4px;'>
                ¡Todo listo para que disfrutes la función, {nombreEsc}!
              </div>
            </td>
          </tr>

          <!-- TARJETA PRINCIPAL DE LA FUNCIÓN -->
          <tr>
            <td style='padding:24px 24px 16px;'>
              <table role='presentation' width='100%' cellspacing='0' cellpadding='0' border='0' style='background-color:#2b313c;border:1px solid #495264;border-radius:12px;'>
                <tr>
                  <td style='padding:18px 20px;'>
                    <div style='font-size:11px;font-weight:700;letter-spacing:1px;text-transform:uppercase;color:#b8c0cc;margin-bottom:4px;'>
                      Tu Película
                    </div>
                    <div style='font-size:21px;font-weight:800;color:#ffffff;line-height:1.25;margin-bottom:14px;'>
                      {peliculaEsc}
                    </div>

                    <table role='presentation' width='100%' cellspacing='0' cellpadding='0' border='0'>
                      <tr>
                        <td width='50%' style='padding:6px 8px 6px 0;vertical-align:top;'>
                          <div style='font-size:11px;color:#b8c0cc;text-transform:uppercase;'>Cine y Sala</div>
                          <div style='font-size:14px;font-weight:700;color:#f1f3f5;margin-top:2px;'>{cineEsc} · {salaEsc}</div>
                        </td>
                        <td width='50%' style='padding:6px 0 6px 8px;vertical-align:top;'>
                          <div style='font-size:11px;color:#b8c0cc;text-transform:uppercase;'>Fecha y Hora</div>
                          <div style='font-size:14px;font-weight:700;color:#f1f3f5;margin-top:2px;'>{fechaEsc}</div>
                        </td>
                      </tr>
                      <tr>
                        <td width='50%' style='padding:10px 8px 0 0;vertical-align:top;'>
                          <div style='font-size:11px;color:#b8c0cc;text-transform:uppercase;'>Butacas</div>
                          <div style='font-size:14px;font-weight:700;color:#ffe082;margin-top:2px;'>{asientosEsc}</div>
                        </td>
                        <td width='50%' style='padding:10px 0 0 8px;vertical-align:top;'>
                          <div style='font-size:11px;color:#b8c0cc;text-transform:uppercase;'>Código / Total</div>
                          <div style='font-size:14px;font-weight:700;color:#4ade80;margin-top:2px;'>{ticketEsc} · {montoTexto}</div>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>

              <p style='margin:14px 0 0;font-size:13px;line-height:1.5;color:#b8c0cc;text-align:center;'>
                📎 <strong style='color:#f1f3f5;'>Adjuntamos tu boleto PDF con código QR.</strong> Preséntalo directamente desde tu celular al ingresar a sala.
              </p>
            </td>
          </tr>

          <!-- BLOQUE PUBLICITARIO 1: CLUB CINERAMA VIP -->
          <tr>
            <td style='padding:8px 24px 16px;'>
              <table role='presentation' width='100%' cellspacing='0' cellpadding='0' border='0' style='background-color:#232833;border:1px solid #f5c542;border-radius:12px;'>
                <tr>
                  <td style='padding:16px 18px;'>
                    {bloqueFidelizacion}
                  </td>
                </tr>
              </table>
            </td>
          </tr>

          <!-- BLOQUE PUBLICITARIO 2: PROMO DULCERÍA + CTA ÚNICO -->
          <tr>
            <td style='padding:0 24px 24px;'>
              <table role='presentation' width='100%' cellspacing='0' cellpadding='0' border='0' style='background-color:#2b313c;border:1px solid #3a4250;border-radius:12px;'>
                <tr>
                  <td style='padding:18px 20px;text-align:center;'>
                    <div style='font-size:12px;font-weight:700;letter-spacing:0.8px;text-transform:uppercase;color:#ff8590;margin-bottom:4px;'>
                      🍿 Completa tu noche de cine
                    </div>
                    <div style='font-size:16px;font-weight:700;color:#ffffff;margin-bottom:6px;'>
                      ¡Llega 15 minutos antes y aprovecha nuestros Combos en Dulcería!
                    </div>
                    <div style='font-size:13px;color:#b8c0cc;line-height:1.45;margin-bottom:16px;'>
                      Canchita recién hecha, bebidas grandes y los mejores estrenos de la semana te esperan en todas nuestras sedes.
                    </div>
                    <a href='https://cinerama-webapp-pe-d6g6egbub8htf6by.chilecentral-01.azurewebsites.net/Cartelera/Index'
                       style='display:inline-block;background-color:#c82333;color:#ffffff;text-decoration:none;font-size:14px;font-weight:700;padding:12px 26px;border-radius:999px;'>
                      Explorar Cartelera y Estrenos →
                    </a>
                  </td>
                </tr>
              </table>
            </td>
          </tr>

          <!-- FOOTER -->
          <tr>
            <td style='background-color:#16191e;padding:16px 24px;text-align:center;border-top:1px solid #3a4250;'>
              <div style='font-size:12px;color:#b8c0cc;margin-bottom:4px;'>
                Gracias por elegir <strong style='color:#f1f3f5;'>CINERAMA</strong> · Tu cine favorito cerca de ti
              </div>
              <div style='font-size:11px;color:#7d8796;'>
                Este correo fue enviado automáticamente tras tu compra digital. Política Cero Papel.
              </div>
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
        }
    }
}
