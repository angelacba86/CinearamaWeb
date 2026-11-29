using System.Data;
using CineramaWebApp.Models.DTOs;
using Dapper;
using Microsoft.Data.SqlClient;

namespace CineramaWebApp.Repositories
{
    public class VentaRepository : IVentaRepository
    {
        private readonly string _connectionString;
        private readonly ILogger<VentaRepository> _logger;

        public VentaRepository(IConfiguration configuration, ILogger<VentaRepository> logger)
        {
            _connectionString = configuration.GetConnectionString("CineramaConnection")!;
            _logger = logger;
        }

        public async Task<VentaResponseDTO> FinalizarCompraAsync(VentaRequestDTO ventaDto)
        {
            using var connection = new SqlConnection(_connectionString);

            var asientosJson = System.Text.Json.JsonSerializer.Serialize(ventaDto.ListaAsientos);
            var urlPDF = $"/boletos/ticket_{Guid.NewGuid():N}.pdf";

            var parametros = new DynamicParameters();
            parametros.Add("@idFuncion", ventaDto.IdFuncion);
            parametros.Add("@idUsuario", ventaDto.IdUsuario);
            parametros.Add("@asientosJson", asientosJson);
            parametros.Add("@urlPDF", urlPDF);
            parametros.Add("@idVentaResultado", dbType: DbType.Int32, direction: ParameterDirection.Output);
            parametros.Add("@puntosCanjeados", ventaDto.PuntosACanjear);
            parametros.Add("@tipoCanje", string.IsNullOrWhiteSpace(ventaDto.TipoCanje) ? "NINGUNO" : ventaDto.TipoCanje);
            parametros.Add("@metodoPago", string.IsNullOrWhiteSpace(ventaDto.MetodoPago) ? "TARJETA" : ventaDto.MetodoPago);

            try
            {
                var resultado = await connection.QueryFirstOrDefaultAsync<dynamic>(
                    "usp_FinalizarCompra",
                    parametros,
                    commandType: CommandType.StoredProcedure);

                return new VentaResponseDTO
                {
                    Exito = true,
                    Mensaje = "Compra procesada exitosamente.",
                    IdVenta = resultado?.idVenta ?? 0,
                    CodigoTicket = resultado?.codigoTicket ?? "",
                    UrlPDF = resultado?.urlPDF ?? "",
                    IdTransaccion = $"TXN-CIN-{DateTime.UtcNow:yyyyMMddHHmmss}-{(resultado?.idVenta ?? 0)}",
                    MontoFinal = resultado?.monto != null ? (decimal)resultado.monto : 0m,
                    MontoBruto = resultado?.montoBruto != null ? (decimal)resultado.montoBruto : 0m,
                    MontoDescuento = resultado?.montoDescuento != null ? (decimal)resultado.montoDescuento : 0m,
                    PuntosCanjeados = resultado?.puntosCanjeados != null ? (int)resultado.puntosCanjeados : 0,
                    PuntosGanados = resultado?.puntosGanados != null ? (int)resultado.puntosGanados : 0,
                    SaldoPuntosActual = resultado?.saldoPuntosActual != null ? (int)resultado.saldoPuntosActual : 0,
                    MetodoPago = resultado?.metodoPago ?? ventaDto.MetodoPago
                };
            }
            catch (SqlException ex) when (ex.Number >= 50000 && ex.Number <= 50099)
            {
                return new VentaResponseDTO
                {
                    Exito = false,
                    Mensaje = ex.Message
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado en usp_FinalizarCompra para función {IdFuncion} y usuario {IdUsuario}", ventaDto.IdFuncion, ventaDto.IdUsuario);
                return new VentaResponseDTO
                {
                    Exito = false,
                    Mensaje = "Tuvimos un problema técnico inesperado al procesar tu compra. Por favor, inténtalo nuevamente en unos momentos."
                };
            }
        }

        public async Task<IEnumerable<object>> ObtenerHistorialComprasAsync(int idUsuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync(
                "sp_ObtenerHistorialCompras",
                new { idUsuario },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<DetalleBoletoDTO?> ObtenerDetalleBoletoAsync(int idVenta)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryFirstOrDefaultAsync<DetalleBoletoDTO>(
                "sp_ObtenerDetalleBoleto",
                new { idVenta },
                commandType: CommandType.StoredProcedure);
        }

        public async Task ActualizarUrlPdfBoletoAsync(int idVenta, string urlPdf)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.ExecuteAsync(
                "sp_ActualizarUrlPdfBoleto",
                new { idVenta, urlPDF = urlPdf },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<BeneficioFidelizacionDTO>> ObtenerCatalogoBeneficiosAsync()
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<BeneficioFidelizacionDTO>(
                "sp_ObtenerCatalogoBeneficios",
                commandType: CommandType.StoredProcedure);
        }

        public async Task<IEnumerable<MovimientoPuntosDTO>> ObtenerMovimientosPuntosAsync(int idUsuario)
        {
            using var connection = new SqlConnection(_connectionString);
            return await connection.QueryAsync<MovimientoPuntosDTO>(
                "sp_ObtenerMovimientosPuntos",
                new { idUsuario },
                commandType: CommandType.StoredProcedure);
        }

        public async Task RevertirCanjePuntosAsync(int idUsuario, int idVenta, int puntosRevertir)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.ExecuteAsync(
                "sp_RevertirCanjePuntos",
                new { idUsuario, idVenta, puntosRevertir },
                commandType: CommandType.StoredProcedure);
        }

        public async Task<decimal> ObtenerPrecioFuncionAsync(int idFuncion)
        {
            using var connection = new SqlConnection(_connectionString);
            var precio = await connection.QueryFirstOrDefaultAsync<decimal?>(
                "SELECT precioUnitario FROM Funcion WHERE idFuncion = @idFuncion",
                new { idFuncion });
            return precio ?? 15.00m;
        }
    }
}
