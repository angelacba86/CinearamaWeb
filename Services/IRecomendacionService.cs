using CineramaWebApp.Models.DTOs;

namespace CineramaWebApp.Services
{
    public interface IRecomendacionService
    {
        Task<WatsonWebhookResponseDTO> ProcesarConsultaAsync(WatsonWebhookRequestDTO request);
        string DetectarIntencionLocal(string? texto);
    }
}
