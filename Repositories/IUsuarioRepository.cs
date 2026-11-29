using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Models.Entities;

namespace CineramaWebApp.Repositories
{
    public interface IUsuarioRepository
    {
        Task<UsuarioSesionDTO?> AutenticarUsuarioAsync(string email, string passwordHash);
        Task<int> RegistrarUsuarioClienteAsync(Usuario usuario);
        Task<int> ObtenerPuntosUsuarioAsync(int idUsuario);
        Task<IEnumerable<GeneroDTO>> ListarGenerosAsync();
        Task GuardarPreferenciasUsuarioAsync(int idUsuario, List<int> generosIds, string formatoPreferido, int? sedeHabitual);
        Task<IEnumerable<PreferenciaUsuarioDTO>> ObtenerPreferenciasUsuarioAsync(int idUsuario);
    }
}
