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

        [Fact]
        public void SugerirMejoresAsientos_SalaVacia8x20_DebeElegirCentroFilaE()
        {
            var mapa = new List<AsientoMapaDTO>();
            int id = 1;
            foreach (var fila in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
            {
                for (int num = 1; num <= 20; num++)
                {
                    mapa.Add(new AsientoMapaDTO { IdAsiento = id++, Fila = fila, Numero = num, Ocupado = false });
                }
            }

            var (asientos, contiguos, _) = RecomendacionService.SugerirMejoresAsientos(mapa, 2);

            Assert.True(contiguos);
            Assert.Equal(2, asientos.Count);
            Assert.All(asientos, a => Assert.Equal("E", a.Fila));
            Assert.Equal(new[] { 10, 11 }, asientos.Select(a => a.Numero).ToArray());
        }

        [Fact]
        public void SugerirMejoresAsientos_CentroOcupado_DebeEsquivarYBuscarContiguosCercanos()
        {
            var mapa = new List<AsientoMapaDTO>();
            int id = 1;
            foreach (var fila in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
            {
                for (int num = 1; num <= 20; num++)
                {
                    bool ocupado = fila == "E" && (num == 10 || num == 11);
                    mapa.Add(new AsientoMapaDTO { IdAsiento = id++, Fila = fila, Numero = num, Ocupado = ocupado });
                }
            }

            var (asientos, contiguos, _) = RecomendacionService.SugerirMejoresAsientos(mapa, 2);

            Assert.True(contiguos);
            Assert.Equal(2, asientos.Count);
            Assert.DoesNotContain(asientos, a => a.Fila == "E" && (a.Numero == 10 || a.Numero == 11));
        }

        [Fact]
        public async Task ProcesarConsultaAsync_MejorAsientoYSalaConPocasButacas_DebeRetornarLinkPreseleccionadoYAviso()
        {
            var carteleraMock = new Mock<ICarteleraRepository>();
            var svc = new RecomendacionService(_recRepoMock.Object, _cineRepoMock.Object, carteleraMock.Object);

            _recRepoMock.Setup(r => r.ObtenerHorariosDisponiblesHoyAsync("Spider-Man", null))
                .ReturnsAsync(new List<HorarioDisponibleDTO>
                {
                    new()
                    {
                        IdFuncion = 55,
                        IdPelicula = 1,
                        Titulo = "Spider-Man: Un Nuevo Día",
                        Cine = "CINERAMA PACIFICO",
                        Ciudad = "Lima",
                        NumeroSala = 2,
                        Horario = DateTime.Today.AddHours(20),
                        PrecioUnitario = 23.00m,
                        AsientosLibres = 8
                    }
                });

            // Sala con solo 8 asientos libres (E9..E16 libres, resto ocupados)
            var mapa = new List<AsientoMapaDTO>();
            int id = 1;
            foreach (var fila in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
            {
                for (int num = 1; num <= 20; num++)
                {
                    bool libre = fila == "E" && num >= 9 && num <= 16;
                    mapa.Add(new AsientoMapaDTO { IdAsiento = id++, Fila = fila, Numero = num, Ocupado = !libre });
                }
            }
            carteleraMock.Setup(c => c.ObtenerMapaAsientosAsync(55)).ReturnsAsync(mapa);

            // Incluso si Watson envió intent = "horarios_hoy", el mensaje pide mejores asientos
            var resp = await svc.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "horarios_hoy",
                Mensaje = "Recomiéndame 2 mejores asientos para Spider-Man"
            });

            Assert.True(resp.Exito);
            Assert.Equal("recomendar_asiento", resp.IntentDetectado);
            Assert.Contains("E-10, E-11", resp.RespuestaTexto);
            Assert.Contains("quedan pocas butacas", resp.RespuestaTexto, StringComparison.OrdinalIgnoreCase);
            Assert.Single(resp.Tarjetas);
            Assert.Contains("asientos=E10%2CE11", resp.Tarjetas[0].UrlAccion);
            Assert.Contains("Quedan pocas butacas", resp.Tarjetas[0].Descripcion);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_CuandoUsuarioDiceEstoyEnLima_DebeFiltrarSoloPorLimaSinFallbackAOtrasCiudades()
        {
            _cineRepoMock.Setup(c => c.ListarCinesAsync(null))
                .ReturnsAsync(new List<Models.Entities.Cine>
                {
                    new() { IdCine = 1, Nombre = "CINERAMA PACIFICO", Ciudad = "Lima" },
                    new() { IdCine = 4, Nombre = "CINERAMA PIURA", Ciudad = "Piura" }
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(null, 1, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 1,
                        Titulo = "Spider-Man: Un Nuevo Día",
                        Genero = "Acción",
                        DuracionMinutos = 145,
                        Clasificacion = "14+",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(14).AddMinutes(30),
                        NombreCine = "CINERAMA PACIFICO"
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_pelicula",
                Mensaje = "estoy en Lima, recomiéndame una película"
            });

            Assert.True(resp.Exito);
            Assert.Contains("Lima (CINERAMA PACIFICO)", resp.RespuestaTexto);
            Assert.Single(resp.Tarjetas);
            Assert.Contains("CINERAMA PACIFICO", resp.Tarjetas[0].Descripcion);
            Assert.Equal("/Cartelera/Detalle/1?idCine=1&ciudad=Lima", resp.Tarjetas[0].UrlAccion);
            _recRepoMock.Verify(r => r.RecomendarPeliculasAsync(null, 1, null, null, null), Times.Once);
            _recRepoMock.Verify(r => r.RecomendarPeliculasAsync(null, null, null, null, null), Times.Never);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_CuandoUsuarioTieneContextoCiudadLimaSinFunciones_NoDebeMostrarOtrasCiudades()
        {
            _cineRepoMock.Setup(c => c.ListarCinesAsync(null))
                .ReturnsAsync(new List<Models.Entities.Cine>
                {
                    new() { IdCine = 1, Nombre = "CINERAMA PACIFICO", Ciudad = "Lima" },
                    new() { IdCine = 3, Nombre = "CINERAMA CHIMBOTE", Ciudad = "Chimbote" }
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(null, 1, null, null, null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>());

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_pelicula",
                Mensaje = "Recomiéndame una película\n[Contexto interno de sesión: ciudad=Lima]"
            });

            Assert.True(resp.Exito);
            Assert.Empty(resp.Tarjetas);
            Assert.Contains("Lima (CINERAMA PACIFICO)", resp.RespuestaTexto);
            _recRepoMock.Verify(r => r.RecomendarPeliculasAsync(null, null, null, null, null), Times.Never);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_PlanFamiliarConSedeHabitual_DebeRespetarSedeHabitual()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(20))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 20,
                    PrimerNombre = "Juan",
                    SedeHabitual = 3
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(20, 3, null, "Apta", null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 2,
                        Titulo = "Toy Story 5",
                        Genero = "Animación / Aventura",
                        DuracionMinutos = 100,
                        Clasificacion = "Apta",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(20).AddMinutes(15),
                        NombreCine = "CINERAMA CHIMBOTE"
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_por_plan",
                Plan = "ninos",
                UserId = 20
            });

            Assert.True(resp.Exito);
            Assert.Single(resp.Tarjetas);
            Assert.Contains("CINERAMA CHIMBOTE", resp.Tarjetas[0].Descripcion);
            Assert.Equal("/Cartelera/Detalle/2?idCine=3", resp.Tarjetas[0].UrlAccion);
            _recRepoMock.Verify(r => r.RecomendarPeliculasAsync(20, 3, null, "Apta", null), Times.Once);
        }

        [Fact]
        public async Task ProcesarConsultaAsync_FamiliarEnLaNoche3Personas_DebeFiltrarPorSedeNocheY3Asientos()
        {
            _recRepoMock.Setup(r => r.ObtenerPerfilCinefiloAsync(20))
                .ReturnsAsync(new PerfilCinefiloDTO
                {
                    IdUsuario = 20,
                    PrimerNombre = "Juan",
                    SedeHabitual = 3
                });

            _recRepoMock.Setup(r => r.RecomendarPeliculasAsync(20, 3, null, "Apta", null))
                .ReturnsAsync(new List<PeliculaRecomendadaDTO>
                {
                    new()
                    {
                        IdPelicula = 2,
                        Titulo = "Toy Story 5",
                        Genero = "Animación / Aventura",
                        DuracionMinutos = 100,
                        Clasificacion = "Apta",
                        PrecioMinimo = 18.00m,
                        ProximoHorario = DateTime.Today.AddHours(14).AddMinutes(30),
                        NombreCine = "CINERAMA CHIMBOTE"
                    }
                });

            _recRepoMock.Setup(r => r.ObtenerHorariosDisponiblesHoyAsync("Toy Story 5", 3))
                .ReturnsAsync(new List<HorarioDisponibleDTO>
                {
                    new()
                    {
                        IdFuncion = 101,
                        IdPelicula = 2,
                        Titulo = "Toy Story 5",
                        Cine = "CINERAMA CHIMBOTE",
                        Ciudad = "Chimbote",
                        NumeroSala = 2,
                        Horario = DateTime.Today.AddHours(14).AddMinutes(30),
                        PrecioUnitario = 21.00m,
                        AsientosLibres = 160
                    },
                    new()
                    {
                        IdFuncion = 102,
                        IdPelicula = 2,
                        Titulo = "Toy Story 5",
                        Cine = "CINERAMA CHIMBOTE",
                        Ciudad = "Chimbote",
                        NumeroSala = 2,
                        Horario = DateTime.Today.AddHours(20).AddMinutes(15),
                        PrecioUnitario = 26.00m,
                        AsientosLibres = 160
                    }
                });

            var resp = await _service.ProcesarConsultaAsync(new WatsonWebhookRequestDTO
            {
                Intent = "recomendar_por_plan",
                Mensaje = "recomendacion para pelicula familiar en la noche 3 personas",
                UserId = 20
            });

            Assert.True(resp.Exito);
            Assert.Equal("recomendar_asiento", resp.IntentDetectado);
            Assert.Contains("CINERAMA CHIMBOTE", resp.RespuestaTexto);
            Assert.Contains("20:15", resp.RespuestaTexto);
            Assert.Contains("3 entradas", resp.RespuestaTexto);
            Assert.Single(resp.Tarjetas);
            Assert.Contains("idFuncion=102", resp.Tarjetas[0].UrlAccion);
        }
    }
}
