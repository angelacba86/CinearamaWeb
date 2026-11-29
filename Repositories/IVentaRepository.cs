using CineramaWebApp.Models.DTOs;

namespace CineramaWebApp.Repositories
{
    public interface IVentaRepository
    {
        Task<VentaResponseDTO> FinalizarCompraAsync(VentaRequestDTO ventaDto);
        Task<IEnumerable<object>> ObtenerHistorialComprasAsync(int idUsuario);
        Task<DetalleBoletoDTO?> ObtenerDetalleBoletoAsync(int idVenta);
        Task ActualizarUrlPdfBoletoAsync(int idVenta, string urlPdf);
        Task<IEnumerable<BeneficioFidelizacionDTO>> ObtenerCatalogoBeneficiosAsync();
        Task<IEnumerable<MovimientoPuntosDTO>> ObtenerMovimientosPuntosAsync(int idUsuario);
        Task RevertirCanjePuntosAsync(int idUsuario, int idVenta, int puntosRevertir);
        Task<decimal> ObtenerPrecioFuncionAsync(int idFuncion);
    }
}
