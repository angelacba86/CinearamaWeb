namespace CineramaWebApp.Services
{
    public interface IBoletoService
    {
        Task<(string UrlRelativa, string RutaFisica)> GenerarTicketPdfAsync(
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
            string metodoPago = "TARJETA");
    }
}
