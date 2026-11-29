using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;
using CineramaWebApp.Services;
using Moq;
using Xunit;

namespace CineramaWebApp.Tests.Unit
{
    public class VentaServiceTests
    {
        private readonly Mock<IVentaRepository> _ventaRepoMock;
        private readonly VentaService _service;

        public VentaServiceTests()
        {
            _ventaRepoMock = new Mock<IVentaRepository>();
            _service = new VentaService(_ventaRepoMock.Object);
        }

        [Fact]
        public async Task ProcesarVentaAsync_SinAsientos_DebeRechazarSinLlamarRepositorio()
        {
            var dto = new VentaRequestDTO
            {
                IdFuncion = 1,
                IdUsuario = 1,
                ListaAsientos = new List<int>()
            };

            var resultado = await _service.ProcesarVentaAsync(dto);

            Assert.False(resultado.Exito);
            _ventaRepoMock.Verify(r => r.FinalizarCompraAsync(It.IsAny<VentaRequestDTO>()), Times.Never);
        }

        [Fact]
        public async Task ProcesarVentaAsync_MasDe6Asientos_DebeRechazarPorLimiteMaximo()
        {
            var dto = new VentaRequestDTO
            {
                IdFuncion = 1,
                IdUsuario = 1,
                ListaAsientos = new List<int> { 1, 2, 3, 4, 5, 6, 7 },
                MetodoPago = "YAPE_PLIN"
            };

            var resultado = await _service.ProcesarVentaAsync(dto);

            Assert.False(resultado.Exito);
            Assert.Contains("6 butacas", resultado.Mensaje);
            _ventaRepoMock.Verify(r => r.FinalizarCompraAsync(It.IsAny<VentaRequestDTO>()), Times.Never);
        }

        [Theory]
        [InlineData("4532015112830366", true)]
        [InlineData("4111111111111111", true)]
        [InlineData("4532015112830367", false)]
        [InlineData("1234567890123456", false)]
        public void ValidarLuhn_DebeDistinguirTarjetasValidasEInvalidas(string numero, bool esperado)
        {
            Assert.Equal(esperado, VentaService.ValidarLuhn(numero));
        }

        [Fact]
        public void ValidarDatosTarjeta_TarjetaVencida_DebeRetornarErrorAmigable()
        {
            var error = VentaService.ValidarDatosTarjeta("4532015112830366", "01/20", "123", "Angela Barrenechea");

            Assert.NotNull(error);
            Assert.Contains("vencida", error, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task ProcesarVentaAsync_ConTarjetaValida_DebeDelegarARepositorio()
        {
            var dto = new VentaRequestDTO
            {
                IdFuncion = 4316,
                IdUsuario = 10,
                ListaAsientos = new List<int> { 1, 2 },
                MetodoPago = "TARJETA",
                NumeroTarjeta = "4532015112830366",
                FechaVencimiento = "12/29",
                Cvv = "123",
                TitularTarjeta = "Angela Barrenechea"
            };

            _ventaRepoMock
                .Setup(r => r.FinalizarCompraAsync(It.IsAny<VentaRequestDTO>()))
                .ReturnsAsync(new VentaResponseDTO
                {
                    Exito = true,
                    IdVenta = 99,
                    CodigoTicket = "QR-CINERAMA-99",
                    MontoFinal = 50.00m
                });

            var resultado = await _service.ProcesarVentaAsync(dto);

            Assert.True(resultado.Exito);
            Assert.Equal(99, resultado.IdVenta);
            _ventaRepoMock.Verify(r => r.FinalizarCompraAsync(It.IsAny<VentaRequestDTO>()), Times.Once);
        }

        [Fact]
        public async Task ProcesarVentaAsync_ConYapePlin_NoRequiereDatosDeTarjeta()
        {
            var dto = new VentaRequestDTO
            {
                IdFuncion = 4316,
                IdUsuario = 10,
                ListaAsientos = new List<int> { 3 },
                MetodoPago = "YAPE_PLIN"
            };

            _ventaRepoMock
                .Setup(r => r.FinalizarCompraAsync(It.IsAny<VentaRequestDTO>()))
                .ReturnsAsync(new VentaResponseDTO { Exito = true, IdVenta = 100 });

            var resultado = await _service.ProcesarVentaAsync(dto);

            Assert.True(resultado.Exito);
            Assert.Equal(100, resultado.IdVenta);
        }
    }
}
