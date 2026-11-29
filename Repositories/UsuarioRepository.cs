using System.Data;
using System.Text.Json;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Models.Entities;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CineramaWebApp.Repositories
{
    public class UsuarioRepository : IUsuarioRepository
    {
        private readonly string _connectionString;

        public UsuarioRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("CineramaConnection")!;
        }

        public async Task<UsuarioSesionDTO?> AutenticarUsuarioAsync(string email, string passwordHash)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<UsuarioSesionDTO>(
                "sp_AutenticarUsuario",
                new { email, passwordHash },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<int> RegistrarUsuarioClienteAsync(Usuario usuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.ExecuteScalarAsync<int>(
                "sp_RegistrarUsuarioCliente",
                new
                {
                    nombres = usuario.Nombre,
                    apellidos = usuario.Apellido,
                    email = usuario.Email,
                    passwordHash = usuario.PasswordHash,
                    celular = usuario.Telefono,
                    fechaNacimiento = usuario.FechaNacimiento
                },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<int> ObtenerPuntosUsuarioAsync(int idUsuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<int>(
                "SELECT puntosFidelizacion FROM UsuarioRegistrado WHERE idUsuario = @idUsuario",
                new { idUsuario }
            );
        }

        public async Task<IEnumerable<GeneroDTO>> ListarGenerosAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<GeneroDTO>(
                "sp_ListarGeneros",
                commandType: CommandType.StoredProcedure);
        }

        public async Task GuardarPreferenciasUsuarioAsync(int idUsuario, List<int> generosIds, string formatoPreferido, int? sedeHabitual)
        {
            using var connection = new SqlConnection(_connectionString);
            var generosIdsJson = JsonSerializer.Serialize(generosIds);
            await connection.ExecuteAsync(
                "sp_RegistrarPreferenciasUsuario",
                new
                {
                    idUsuario,
                    generosIdsJson,
                    formatoPreferido = string.IsNullOrWhiteSpace(formatoPreferido) ? "2D - Subtitulada" : formatoPreferido,
                    sedeHabitual
                },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<PreferenciaUsuarioDTO>> ObtenerPreferenciasUsuarioAsync(int idUsuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<PreferenciaUsuarioDTO>(
                "sp_ObtenerPreferenciasUsuario",
                new { idUsuario },
                commandType: CommandType.StoredProcedure);
        }
    }
}
