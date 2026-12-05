using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;
using CineramaWebApp.Services;
using Moq;
using Xunit;

namespace CineramaWebApp.Tests.Unit
{
    public class RecomendacionServiceTests
    {
        private readonly Mock<IRecomendacionRepository> _recRepoMock;
        private readonly Mock<ICineRepository> _cineRepoMock;
        private readonly RecomendacionService _service;

        public RecomendacionServiceTests()
        {
            _recRepoMock = new Mock<IRecomendacionRepository>();
            _cineRepoMock = new Mock<ICineRepository>();
            _service = new RecomendacionService(_recRepoMock.Object, _cineRepoMock.Object);
        }

        [Theory]
        [InlineData("Recomiéndame una película", "recomendar_pelicula")]
        [InlineData("¿Qué horarios disponibles hay hoy?", "horarios_hoy")]
        [InlineData("¿Cuántos puntos tengo?", "consultar_puntos")]
        [InlineData("Quiero descargar mi último boleto", "mi_ultimo_boleto")]
        [InlineData("¿Qué películas de terror hay?", "buscar_por_genero")]
        [InlineData("Voy con niños hoy", "recomendar_por_plan")]
        [InlineData("¿Aceptan Yape o Plin?", "soporte_compra")]
        public void DetectarIntencionLocal_DebeClasificarCorrectamente(string mensaje, string intentEsperado)
        {
            var intent = _service.DetectarIntencionLocal(mensaje);
            Assert.Equal(intentEsperado, intent);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_RecomendarPelicula_DebeRetornarTarjetasPersonalizadas()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(10))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 10,
                    PrimerNombre = "Angela",
                    PuntosFidelizacion = 120,
                    GenerosPreferidos = "Acción, Comedia, Drama"
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(10, null, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 1,
                        Titulo = "Spider-Man: Un Nuevo Día",
                        Genero = "Acción / Aventura",
                        DuracionMinutos = 148,
                        Clasificacion = "14+",
                        PrecioMinimo = 25.00m,
                        ProximoHorario = DateTime.Today.AddHours(18),
                        NombreCine = "CINERAMA PACIFICO"
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_pelicula",
                UserId = 10
            });

            Assert.True(resp.Exito);
            Assert.Contains("Hola Angela", resp.RespuestaTexto);
            Assert.Contains("Acción, Comedia, Drama", resp.RespuestaTexto);
            Assert.Single(resp.Tarjetas);
            Assert.Equal("/Cartelera/Detalle/1", resp.Tarjetas[0].UrlAccion);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_ConsultarPuntos_Con120Puntos_DebeIndicarEntradaGratis()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(10))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 10,
                    PrimerNombre = "Angela",
                    PuntosFidelizacion = 120
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "consultar_puntos",
                UserId = 10
            });

            Assert.True(resp.Exito);
            Assert.Contains("120 Puntos Cinerama", resp.RespuestaTexto);
            Assert.Contains("Entrada 2D Gratis", resp.RespuestaTexto);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_BoletosVigentes_ConUsuarioLogueado_DebeRetornarLinksPdf()
        {
            _recRepoMock.Setup(r => r.ObtenerBoletosVigentesUsuarioAsync(10))
                .ReturnsAsync(new List<UltimoBoletoDTO>
                {
                    new()
                    {
                        IdVenta = 16,
                        CodigoTicket = "QR-CINERAMA-16",
                        UrlPDF = "/boletos/ticket_16.pdf",
                        Pelicula = "Spider-Man: Un Nuevo Día",
                        Cine = "CINERAMA PACIFICO",
                        Sala = "Sala 2",
                        Horario = DateTime.Now.AddHours(2),
                        MontoFinal = 24.00m
                    },
                    new()
                    {
                        IdVenta = 17,
                        CodigoTicket = "QR-CINERAMA-17",
                        UrlPDF = "/boletos/ticket_17.pdf",
                        Pelicula = "Moana 2",
                        Cine = "CINERAMA MINKA",
                        Sala = "Sala 1",
                        Horario = DateTime.Now.AddDays(1),
                        MontoFinal = 18.00m
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "mi_ultimo_boleto",
                UserId = 10
            });

            Assert.True(resp.Exito);
            Assert.Equal(2, resp.Tarjetas.Count);
            Assert.Equal("/boletos/ticket_16.pdf", resp.Tarjetas[0].UrlAccion);
            Assert.Equal("/boletos/ticket_17.pdf", resp.Tarjetas[1].UrlAccion);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_ConContextoEnMensaje_DebeExtraerUserIdYUsarGenerosFavoritos()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(4))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 4,
                    PrimerNombre = "Angela",
                    GenerosPreferidos = "Acción, Suspenso, Terror",
                    SedeHabitual = 1
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(4, 1, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 8,
                        Titulo = "La Caja del Demonio",
                        Genero = "Terror",
                        DuracionMinutos = 105,
                        Clasificacion = "14+",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(19),
                        NombreCine = "CINERAMA PACIFICO"
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_pelicula",
                Mensaje = "Recomiéndame una película\n[Contexto interno de sesión: userId=4, email=angelaba18@gmail.com]",
                Genero = "favoritos"
            });

            Assert.True(resp.Exito);
            Assert.Contains("Hola Angela", resp.RespuestaTexto);
            Assert.Contains("Acción, Suspenso, Terror", resp.RespuestaTexto);
            Assert.Single(resp.Tarjetas);
            Assert.Equal("La Caja del Demonio", resp.Tarjetas[0].Titulo);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_FallbackSinFuncionesEnSede_DebeConservarIdUsuario()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(4))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 4,
                    PrimerNombre = "Angela",
                    GenerosPreferidos = "Terror, Suspenso",
                    SedeHabitual = 99
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(4, 99, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>());

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(4, null, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 8,
                        Titulo = "La Caja del Demonio",
                        Genero = "Terror",
                        DuracionMinutos = 105,
                        Clasificacion = "14+",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(20),
                        NombreCine = "CINERAMA MINKA"
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_pelicula",
                UserId = 4
            });

            Assert.True(resp.Exito);
            Assert.Single(resp.Tarjetas);
            Assert.Equal("La Caja del Demonio", resp.Tarjetas[0].Titulo);
            _recRepoMock.Verify(r => r.RecomendarPeliculasAsync(4, null, null, null, null), Times.Once);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_ConSoloDosCoincidencias_NoDebeRellenarConOtrosGeneros()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(7))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 7,
                    PrimerNombre = "Angela",
                    GenerosPreferidos = "Drama, Suspenso, Terror",
                    SedeHabitual = 1
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(7, 1, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 8,
                        Titulo = "La Caja del Demonio",
                        Genero = "Terror",
                        DuracionMinutos = 105,
                        Clasificacion = "14+",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(18),
                        NombreCine = "CINERAMA PACIFICO"
                    },
                    new()
                    {
                        IdPelicula = 6,
                        Titulo = "Dune: Parte Dos",
                        Genero = "Ciencia Ficción / Drama",
                        DuracionMinutos = 166,
                        Clasificacion = "14+",
                        PrecioMinimo = 25.00m,
                        ProximoHorario = DateTime.Today.AddHours(19),
                        NombreCine = "CINERAMA PACIFICO"
                    },
                    new()
                    {
                        IdPelicula = 4,
                        Titulo = "Moana 2",
                        Genero = "Animación / Aventura",
                        DuracionMinutos = 100,
                        Clasificacion = "Apta",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(17),
                        NombreCine = "CINERAMA PACIFICO"
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_pelicula",
                UserId = 7
            });

            Assert.True(resp.Exito);
            Assert.Equal(2, resp.Tarjetas.Count);
            Assert.DoesNotContain(resp.Tarjetas, t => t.Titulo == "Moana 2");
            Assert.Contains(resp.Tarjetas, t => t.Titulo == "La Caja del Demonio");
            Assert.Contains(resp.Tarjetas, t => t.Titulo == "Dune: Parte Dos");
        }
    }
}
