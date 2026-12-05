using System.Data;
using CineramaWebApp.Models.DTOs;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CineramaWebApp.Repositories
{
    public class RecomendacionRepository : IRecomendacionRepository
    {
        private readonly string _connectionString;

        public RecomendacionRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("CineramaConnection")!;
        }

        public async Task<PerfilCinefiloDTO?> ObtenerPerfilCinefiloAsync(int idUsuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<PerfilCinefiloDTO>(
                "sp_ObtenerPerfilCinefiloUsuario",
                new { idUsuario },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<int?> ObtenerIdUsuarioPorEmailAsync(string email)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<int?>(
                "SELECT idUsuario FROM Usuario WHERE LOWER(email) = LOWER(@email)",
                new { email = email.Trim() });
        }

        public async Task<IEnumerable<PeliculaRecomendadaDTO>> RecomendarPeliculasAsync(
            int? idUsuario = null,
            int? idCine = null,
            string? generoFiltro = null,
            string? clasificacionFiltro = null,
            int? duracionMax = null)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<PeliculaRecomendadaDTO>(
                "sp_RecomendarPeliculasPorHistorial",
                new
                {
                    idUsuario,
                    idCine,
                    generoFiltro,
                    clasificacionFiltro,
                    duracionMax
                },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<HorarioDisponibleDTO>> ObtenerHorariosDisponiblesHoyAsync(string? tituloFiltro = null, int? idCine = null)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<HorarioDisponibleDTO>(
                "sp_ObtenerHorariosDisponiblesHoy",
                new { tituloFiltro, idCine },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<UltimoBoletoDTO>> ObtenerBoletosVigentesUsuarioAsync(int idUsuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<UltimoBoletoDTO>(
                "sp_ObtenerUltimoBoletoUsuario",
                new { idUsuario },
                commandType: CommandType.StoredProcedure);
        }
    }
}
