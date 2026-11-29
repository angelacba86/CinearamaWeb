using CineramaWebApp.Repositories;
using CineramaWebApp.Services;
using Moq;
using Xunit;

namespace CineramaWebApp.Tests.Unit
{
    public class FidelizacionServiceTests
    {
        private readonly FidelizacionService _service;

        public FidelizacionServiceTests()
        {
            var ventaRepoMock = new Mock<IVentaRepository>();
            var usuarioRepoMock = new Mock<IUsuarioRepository>();
            _service = new FidelizacionService(ventaRepoMock.Object, usuarioRepoMock.Object);
        }

        [Fact]
        public void CalcularEquivalenciaDescuento_EntradaGratis_Con100Puntos_DebeAplicarDescuentoDeUnaEntrada()
        {
            var resultado = _service.CalcularEquivalenciaDescuento(
                saldoDisponible: 120,
                puntosSolicitados: 100,
                tipoCanje: "ENTRADA_GRATIS",
                montoBruto: 25.00m,
                precioUnitario: 25.00m);

            Assert.True(resultado.EsValido);
            Assert.Equal(100, resultado.PuntosAplicados);
            Assert.Equal(25.00m, resultado.MontoDescuento);
            Assert.Equal(0.00m, resultado.TotalFinal);
        }

        [Fact]
        public void CalcularEquivalenciaDescuento_EntradaGratis_ConSaldoInsuficiente_DebeRechazar()
        {
            var resultado = _service.CalcularEquivalenciaDescuento(
                saldoDisponible: 80,
                puntosSolicitados: 100,
                tipoCanje: "ENTRADA_GRATIS",
                montoBruto: 25.00m,
                precioUnitario: 25.00m);

            Assert.False(resultado.EsValido);
            Assert.Equal(25.00m, resultado.TotalFinal);
            Assert.Contains("100 pts", resultado.Mensaje);
        }

        [Fact]
        public void CalcularEquivalenciaDescuento_DescuentoMonto_MultiploDe10_DebeAplicarUnSolPorCada10Puntos()
        {
            var resultado = _service.CalcularEquivalenciaDescuento(
                saldoDisponible: 50,
                puntosSolicitados: 30,
                tipoCanje: "DESCUENTO_MONTO",
                montoBruto: 25.00m,
                precioUnitario: 25.00m);

            Assert.True(resultado.EsValido);
            Assert.Equal(30, resultado.PuntosAplicados);
            Assert.Equal(3.00m, resultado.MontoDescuento);
            Assert.Equal(22.00m, resultado.TotalFinal);
        }

        [Fact]
        public void CalcularEquivalenciaDescuento_DescuentoMonto_NoMultiploDe10_DebeRechazar()
        {
            var resultado = _service.CalcularEquivalenciaDescuento(
                saldoDisponible: 50,
                puntosSolicitados: 15,
                tipoCanje: "DESCUENTO_MONTO",
                montoBruto: 25.00m,
                precioUnitario: 25.00m);

            Assert.False(resultado.EsValido);
            Assert.Equal(25.00m, resultado.TotalFinal);
        }

        [Fact]
        public void CalcularEquivalenciaDescuento_DescuentoSuperiorAlTotal_DebeTopeEnMontoBruto()
        {
            var resultado = _service.CalcularEquivalenciaDescuento(
                saldoDisponible: 500,
                puntosSolicitados: 300,
                tipoCanje: "DESCUENTO_MONTO",
                montoBruto: 25.00m,
                precioUnitario: 25.00m);

            Assert.True(resultado.EsValido);
            Assert.Equal(25.00m, resultado.MontoDescuento);
            Assert.Equal(0.00m, resultado.TotalFinal);
            Assert.Equal(250, resultado.PuntosAplicados);
        }

        [Fact]
        public void CalcularEquivalenciaDescuento_SinCanje_DebeMantenerMontoOriginal()
        {
            var resultado = _service.CalcularEquivalenciaDescuento(
                saldoDisponible: 100,
                puntosSolicitados: 0,
                tipoCanje: "NINGUNO",
                montoBruto: 50.00m,
                precioUnitario: 25.00m);

            Assert.True(resultado.EsValido);
            Assert.Equal(0, resultado.PuntosAplicados);
            Assert.Equal(0.00m, resultado.MontoDescuento);
            Assert.Equal(50.00m, resultado.TotalFinal);
        }
    }
}
