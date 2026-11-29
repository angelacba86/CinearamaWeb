using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CineramaWebApp.Services
{
    public class BoletoService : IBoletoService
    {
        private readonly IWebHostEnvironment _env;

        public BoletoService(IWebHostEnvironment env)
        {
            _env = env;
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public async Task<(string UrlRelativa, string RutaFisica)> GenerarTicketPdfAsync(
            int idVenta,
            string codigoTicket,
            string cliente,
            string pelicula,
            string cine,
            string sala,
            string fechaHora,
            List<string> asientos,
            decimal montoTotal,
            decimal montoDescuento = 0m,
            int puntosCanjeados = 0,
            string metodoPago = "TARJETA")
        {
            string folderPath = Path.Combine(_env.WebRootPath, "boletos");
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            string fileName = $"ticket_{idVenta}_{Guid.NewGuid():N}.pdf";
            string filePath = Path.Combine(folderPath, fileName);

            // Generar código QR real en formato PNG (HU07)
            string contenidoQr = $"CINERAMA|{codigoTicket}|VENTA:{idVenta}|PELICULA:{pelicula}|ASIENTOS:{string.Join(",", asientos)}";
            byte[] qrBytes;
            using (var qrGenerator = new QRCodeGenerator())
            using (var qrData = qrGenerator.CreateQrCode(contenidoQr, QRCodeGenerator.ECCLevel.Q))
            using (var qrCode = new PngByteQRCode(qrData))
            {
                qrBytes = qrCode.GetGraphic(8);
            }

            var doc = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A6);
                    page.Margin(14);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(9.5f));

                    page.Header()
                        .Column(h =>
                        {
                            h.Item().AlignCenter()
                                .Text("CINERAMA PERÚ")
                                .Bold().FontSize(14).FontColor(Colors.Red.Darken2);
                            h.Item().AlignCenter()
                                .Text("BOLETO DIGITAL DE ENTRADA")
                                .SemiBold().FontSize(9).FontColor(Colors.Grey.Darken2);
                            h.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Red.Darken2);
                        });

                    page.Content().PaddingVertical(8).Column(col =>
                    {
                        col.Spacing(4);

                        col.Item().Text($"Código Ticket: {codigoTicket}").Bold().FontColor(Colors.Black);
                        col.Item().Text($"Cliente: {cliente}");
                        col.Item().Text($"Cine: {cine}");
                        col.Item().Text($"Película: {pelicula}").Bold().FontSize(10.5f);
                        col.Item().Text($"Sala: {sala}  |  Función: {fechaHora}");
                        col.Item().Text($"Asientos: {string.Join(", ", asientos)}").Bold().FontColor(Colors.Red.Darken2);
                        col.Item().Text($"Método de Pago: {metodoPago}");

                        col.Item().PaddingTop(4).LineHorizontal(0.8f).LineColor(Colors.Grey.Lighten1);

                        if (montoDescuento > 0)
                        {
                            col.Item().AlignRight()
                                .Text($"Descuento ({puntosCanjeados} pts): - S/ {montoDescuento:F2}")
                                .FontSize(9).FontColor(Colors.Green.Darken2);
                        }

                        col.Item().AlignRight()
                            .Text($"Total Pagado: S/ {montoTotal:F2}")
                            .Bold().FontSize(11);

                        // Código QR vectorial/PNG centrado para escaneo en puerta
                        col.Item().PaddingTop(6).AlignCenter().Width(85).Height(85).Image(qrBytes);
                        col.Item().AlignCenter().Text("Escanea este código QR en el ingreso a sala").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
                    });

                    page.Footer()
                        .AlignCenter()
                        .Text("Política Cero Papel — Presente este boleto digital desde su celular.")
                        .FontSize(7.5f).Italic().FontColor(Colors.Grey.Darken1);
                });
            });

            using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                doc.GeneratePdf(stream);
            }

            await Task.CompletedTask;

            return ($"/boletos/{fileName}", filePath);
        }
    }
}
