using CineramaWebApp.Models.DTOs;

namespace CineramaWebApp.Services
{
    public interface IFidelizacionService
    {
        Task<IEnumerable<object>> ObtenerHistorialComprasAsync(int idUsuario);
        Task<int> ObtenerPuntosUsuarioAsync(int idUsuario);
        Task<IEnumerable<BeneficioFidelizacionDTO>> ObtenerCatalogoBeneficiosAsync();
        Task<IEnumerable<MovimientoPuntosDTO>> ObtenerMovimientosPuntosAsync(int idUsuario);
        SimulacionCanjeDTO CalcularEquivalenciaDescuento(int saldoDisponible, int puntosSolicitados, string tipoCanje, decimal montoBruto, decimal precioUnitario);
        Task RevertirCanjePuntosAsync(int idUsuario, int idVenta, int puntosRevertir);
    }
}
