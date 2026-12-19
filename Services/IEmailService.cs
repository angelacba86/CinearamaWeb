namespace CineramaWebApp.Services
{
    public interface IEmailService
    {
        Task<bool> EnviarBoletoAsync(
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
            int saldoPuntosActual = 0);
    }
}
