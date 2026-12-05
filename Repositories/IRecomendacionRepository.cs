using CineramaWebApp.Models.DTOs;

namespace CineramaWebApp.Repositories
{
    public interface IRecomendacionRepository
    {
        Task<PerfilCinefiloDTO?> ObtenerPerfilCinefiloAsync(int idUsuario);
        Task<int?> ObtenerIdUsuarioPorEmailAsync(string email);
        Task<IEnumerable<PeliculaRecomendadaDTO>> RecomendarPeliculasAsync(
            int? idUsuario = null,
            int? idCine = null,
            string? generoFiltro = null,
            string? clasificacionFiltro = null,
            int? duracionMax = null);
        Task<IEnumerable<HorarioDisponibleDTO>> ObtenerHorariosDisponiblesHoyAsync(string? tituloFiltro = null, int? idCine = null);
        Task<IEnumerable<UltimoBoletoDTO>> ObtenerBoletosVigentesUsuarioAsync(int idUsuario);
    }
}
