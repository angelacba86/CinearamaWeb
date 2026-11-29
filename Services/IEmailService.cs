namespace CineramaWebApp.Services
{
    public interface IEmailService
    {
        Task<bool> EnviarBoletoAsync(string destinatario, string nombreCliente, string codigoTicket, string pelicula, string rutaFisicaPdf);
    }
}
