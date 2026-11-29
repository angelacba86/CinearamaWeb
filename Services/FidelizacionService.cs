using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;

namespace CineramaWebApp.Services
{
    public class FidelizacionService : IFidelizacionService
    {
        private readonly IVentaRepository _ventaRepository;
        private readonly IUsuarioRepository _usuarioRepository;

        public FidelizacionService(IVentaRepository ventaRepository, IUsuarioRepository usuarioRepository)
        {
            _ventaRepository = ventaRepository;
            _usuarioRepository = usuarioRepository;
        }

        public async Task<IEnumerable<object>> ObtenerHistorialComprasAsync(int idUsuario)
        {
            return await _ventaRepository.ObtenerHistorialComprasAsync(idUsuario);
        }

        public async Task<int> ObtenerPuntosUsuarioAsync(int idUsuario)
        {
            return await _usuarioRepository.ObtenerPuntosUsuarioAsync(idUsuario);
        }

        public async Task<IEnumerable<BeneficioFidelizacionDTO>> ObtenerCatalogoBeneficiosAsync()
        {
            return await _ventaRepository.ObtenerCatalogoBeneficiosAsync();
        }

        public async Task<IEnumerable<MovimientoPuntosDTO>> ObtenerMovimientosPuntosAsync(int idUsuario)
        {
            return await _ventaRepository.ObtenerMovimientosPuntosAsync(idUsuario);
        }

        public SimulacionCanjeDTO CalcularEquivalenciaDescuento(
            int saldoDisponible,
            int puntosSolicitados,
            string tipoCanje,
            decimal montoBruto,
            decimal precioUnitario)
        {
            if (string.IsNullOrWhiteSpace(tipoCanje) || tipoCanje == "NINGUNO" || puntosSolicitados <= 0)
            {
                return new SimulacionCanjeDTO
                {
                    EsValido = true,
                    Mensaje = "Sin canje de puntos.",
                    PuntosAplicados = 0,
                    MontoDescuento = 0m,
                    TotalFinal = montoBruto
                };
            }

            if (tipoCanje == "ENTRADA_GRATIS")
            {
                if (saldoDisponible < 100)
                {
                    return new SimulacionCanjeDTO
                    {
                        EsValido = false,
                        Mensaje = $"Aún te faltan puntos para una entrada gratis (tienes {saldoDisponible} pts y necesitas 100 pts).",
                        TotalFinal = montoBruto
                    };
                }

                decimal descuento = Math.Min(precioUnitario, montoBruto);
                return new SimulacionCanjeDTO
                {
                    EsValido = true,
                    Mensaje = "Canje de 100 puntos por 1 entrada 2D gratis aplicado.",
                    PuntosAplicados = 100,
                    MontoDescuento = descuento,
                    TotalFinal = Math.Max(0m, montoBruto - descuento)
                };
            }

            if (tipoCanje == "DESCUENTO_MONTO")
            {
                if (puntosSolicitados < 10 || puntosSolicitados % 10 != 0)
                {
                    return new SimulacionCanjeDTO
                    {
                        EsValido = false,
                        Mensaje = "Puedes canjear tus puntos de 10 en 10 (cada 10 pts equivalen a S/ 1.00 de descuento).",
                        TotalFinal = montoBruto
                    };
                }

                if (puntosSolicitados > saldoDisponible)
                {
                    return new SimulacionCanjeDTO
                    {
                        EsValido = false,
                        Mensaje = $"No tienes suficientes puntos para este canje (tu saldo actual es {saldoDisponible} pts).",
                        TotalFinal = montoBruto
                    };
                }

                decimal descuento = puntosSolicitados / 10m;
                int puntosEfectivos = puntosSolicitados;
                if (descuento > montoBruto)
                {
                    descuento = montoBruto;
                    puntosEfectivos = (int)Math.Floor(montoBruto) * 10;
                }

                return new SimulacionCanjeDTO
                {
                    EsValido = true,
                    Mensaje = $"Descuento de S/ {descuento:F2} aplicado ({puntosEfectivos} pts).",
                    PuntosAplicados = puntosEfectivos,
                    MontoDescuento = descuento,
                    TotalFinal = Math.Max(0m, montoBruto - descuento)
                };
            }

            return new SimulacionCanjeDTO
            {
                EsValido = false,
                Mensaje = "Tipo de canje no reconocido.",
                TotalFinal = montoBruto
            };
        }

        public async Task RevertirCanjePuntosAsync(int idUsuario, int idVenta, int puntosRevertir)
        {
            await _ventaRepository.RevertirCanjePuntosAsync(idUsuario, idVenta, puntosRevertir);
        }
    }
}
