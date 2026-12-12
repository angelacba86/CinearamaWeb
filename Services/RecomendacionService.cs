using System.Text.RegularExpressions;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;

namespace CineramaWebApp.Services
{
    public class RecomendacionService : IRecomendacionService
    {
        private readonly IRecomendacionRepository _recomendacionRepository;
        private readonly ICineRepository _cineRepository;

        private static readonly string[] GenerosConocidos =
        {
            "Acción", "Aventura", "Animación", "Ciencia Ficción", "Comedia",
            "Drama", "Fantasía", "Suspenso", "Terror", "Romance"
        };

        public RecomendacionService(
            IRecomendacionRepository recomendacionRepository,
            ICineRepository cineRepository)
        {
            _recomendacionRepository = recomendacionRepository;
            _cineRepository = cineRepository;
        }

        public string DetectarIntencionLocal(string? texto)
        {
            var t = Normalizar(texto);
            if (string.IsNullOrWhiteSpace(t)) return "saludo";

            if (ContieneAlguno(t, "boleto", "entrada", "ticket", "pdf", "qr", "ultima compra", "mi compra"))
                return "mi_ultimo_boleto";

            if (ContieneAlguno(t, "punto", "canje", "descuento", "gratis", "fideliza", "ahorr", "cuanto me alcanza"))
                return "consultar_puntos";

            if (ContieneAlguno(t, "horario", "funcion", "asiento", "butaca", "libre", "disponib", "hoy a las"))
                return "horarios_hoy";

            if (ContieneAlguno(t, "sede", "cine", "ubicacion", "direccion", "donde quedan", "lima", "pacifico", "minka"))
                return "consultar_sedes";

            if (ContieneAlguno(t, "yape", "plin", "tarjeta", "invitado", "pago", "maximo", "cuantas entradas", "como compro"))
                return "soporte_compra";

            if (ContieneAlguno(t, "nino", "niño", "familia", "familiar", "infantil", "hijo", "pareja", "cita", "corta", "rapida", "plan"))
                return "recomendar_por_plan";

            if (ExtraerGenero(t) != null)
                return "buscar_por_genero";

            if (ContieneAlguno(t, "recomiend", "que ver", "sugier", "estreno", "pelicula", "cartelera", "gusto"))
                return "recomendar_pelicula";

            if (ContieneAlguno(t, "hola", "buenas", "buenos", "hey", "ayuda", "menu"))
                return "saludo";

            return "recomendar_pelicula";
        }

        public async Task<WatsonWebhookResponseDTO> ProcesarConsultaAsync(WatsonWebhookRequestDTO request)
        {
            var intent = !string.IsNullOrWhiteSpace(request.Intent)
                ? request.Intent.Trim().TrimStart('#').ToLowerInvariant()
                : (!string.IsNullOrWhiteSpace(request.Action)
                    ? request.Action.Trim().ToLowerInvariant()
                    : DetectarIntencionLocal(request.Mensaje));

            // Extraer userId o email del mensaje si vinieron incrustados en el contexto de sesión
            if ((!request.UserId.HasValue || request.UserId.Value <= 0) && !string.IsNullOrWhiteSpace(request.Mensaje))
            {
                var matchUserId = Regex.Match(request.Mensaje, @"userId\s*=\s*(\d+)", RegexOptions.IgnoreCase);
                if (matchUserId.Success && int.TryParse(matchUserId.Groups[1].Value, out int parsedUserId) && parsedUserId > 0)
                {
                    request.UserId = parsedUserId;
                }
            }

            if (string.IsNullOrWhiteSpace(request.Email) && !string.IsNullOrWhiteSpace(request.Mensaje))
            {
                var matchEmail = Regex.Match(request.Mensaje, @"email\s*=\s*([^\s,\]]+@[^\s,\]]+)", RegexOptions.IgnoreCase);
                if (matchEmail.Success)
                {
                    request.Email = matchEmail.Groups[1].Value.Trim();
                }
            }

            // Resolver userId automáticamente por Email si el agente envió correo
            if ((!request.UserId.HasValue || request.UserId.Value <= 0) && !string.IsNullOrWhiteSpace(request.Email))
            {
                request.UserId = await _recomendacionRepository.ObtenerIdUsuarioPorEmailAsync(request.Email);
            }

            PerfilCinefiloDTO? perfil = null;
            if (request.UserId.HasValue && request.UserId.Value > 0)
            {
                perfil = await _recomendacionRepository.ObtenerPerfilCinefiloAsync(request.UserId.Value);
            }

            string saludoNombre = !string.IsNullOrWhiteSpace(perfil?.PrimerNombre)
                ? $"Hola {perfil.PrimerNombre.Split(' ')[0]}"
                : "Hola";

            return intent switch
            {
                "recomendar_pelicula" or "que_ver_hoy" or "estrenos_mi_gusto" =>
                    await ConstruirRecomendacionPersonalizadaAsync(request, perfil, saludoNombre),

                "buscar_por_genero" =>
                    await ConstruirBusquedaPorGeneroAsync(request),

                "recomendar_por_plan" =>
                    await ConstruirRecomendacionPorPlanAsync(request),

                "horarios_hoy" or "disponibilidad_sala" =>
                    await ConstruirHorariosDisponiblesAsync(request),

                "consultar_puntos" or "simular_descuento" or "como_canjear" =>
                    ConstruirConsultaPuntos(perfil, saludoNombre),

                "mi_ultimo_boleto" =>
                    await ConstruirUltimoBoletoAsync(request.UserId, saludoNombre),

                "consultar_sedes" =>
                    await ConstruirListaSedesAsync(),

                "soporte_compra" or "metodos_pago" =>
                    ConstruirSoporteCompra(),

                _ => ConstruirSaludo(perfil, saludoNombre)
            };
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirRecomendacionPersonalizadaAsync(
            WatsonWebhookRequestDTO request,
            PerfilCinefiloDTO? perfil,
            string saludoNombre)
        {
            // Evitar que valores genéricos enviados por el LLM (ej. "favoritos", "todos") bloqueen el filtro SQL
            string? generoFiltro = LimpiarGeneroFiltro(request.Genero);
            int? idCine = request.CineId ?? perfil?.SedeHabitual;
            var generosFavoritos = ExtraerListaGeneros(perfil?.GenerosPreferidos)
                .Concat(ExtraerListaGeneros(perfil?.GenerosDescubiertos))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            bool sinCoincidenciasFavoritos = false;

            var recomendaciones = (await _recomendacionRepository.RecomendarPeliculasAsync(
                idUsuario: request.UserId,
                idCine: idCine,
                generoFiltro: generoFiltro)).ToList();

            // Si la sede habitual no arrojó resultados, reintentar en todas las sedes conservando idUsuario
            if (!recomendaciones.Any() && request.UserId.HasValue && request.UserId.Value > 0)
            {
                recomendaciones = (await _recomendacionRepository.RecomendarPeliculasAsync(
                    idUsuario: request.UserId,
                    generoFiltro: generoFiltro)).ToList();
            }

            // Si el usuario tiene géneros favoritos y no pidió otro género explícito,
            // devolver SOLO películas que coincidan con sus géneros favoritos (sin rellenar hasta 3 con otros géneros)
            if (string.IsNullOrWhiteSpace(generoFiltro) && generosFavoritos.Any())
            {
                var coincidentes = recomendaciones
                    .Where(p => CoincideConGeneros(p.Genero, generosFavoritos))
                    .ToList();

                // Si el TOP 3 inicial no trajo coincidencias (ej. por historial previo), buscar explícitamente por cada género favorito
                if (!coincidentes.Any())
                {
                    var porGenero = new List<PeliculaRecomendadaDTO>();
                    foreach (var fav in generosFavoritos)
                    {
                        var halladas = await _recomendacionRepository.RecomendarPeliculasAsync(
                            idUsuario: request.UserId,
                            idCine: idCine,
                            generoFiltro: fav);
                        porGenero.AddRange(halladas);
                    }

                    // Si en su sede habitual no hay funciones de esos géneros, buscar en cualquier sede
                    if (!porGenero.Any() && idCine.HasValue)
                    {
                        foreach (var fav in generosFavoritos)
                        {
                            var halladas = await _recomendacionRepository.RecomendarPeliculasAsync(
                                idUsuario: request.UserId,
                                generoFiltro: fav);
                            porGenero.AddRange(halladas);
                        }
                    }

                    coincidentes = porGenero
                        .GroupBy(p => p.IdPelicula)
                        .Select(g => g.First())
                        .OrderByDescending(p => p.PuntajeAfinidad)
                        .ThenBy(p => p.ProximoHorario)
                        .Take(3)
                        .ToList();
                }

                if (coincidentes.Any())
                {
                    recomendaciones = coincidentes;
                }
                else
                {
                    sinCoincidenciasFavoritos = true;
                    if (!recomendaciones.Any())
                    {
                        recomendaciones = (await _recomendacionRepository.RecomendarPeliculasAsync()).ToList();
                    }
                }
            }
            else if (!recomendaciones.Any())
            {
                recomendaciones = (await _recomendacionRepository.RecomendarPeliculasAsync()).ToList();
            }

            string contextoPerfil = "";
            if (!string.IsNullOrWhiteSpace(perfil?.GenerosPreferidos) && !string.IsNullOrWhiteSpace(perfil?.GenerosDescubiertos))
            {
                contextoPerfil = $" según tus gustos favoritos ({perfil.GenerosPreferidos}) y tu historial reciente ({perfil.GenerosDescubiertos})";
            }
            else if (!string.IsNullOrWhiteSpace(perfil?.GenerosPreferidos))
            {
                contextoPerfil = $" según tus gustos favoritos ({perfil.GenerosPreferidos})";
            }
            else if (!string.IsNullOrWhiteSpace(perfil?.GenerosDescubiertos))
            {
                contextoPerfil = $" según tu historial reciente ({perfil.GenerosDescubiertos})";
            }
            else if (!string.IsNullOrWhiteSpace(perfil?.GenerosComprados))
            {
                contextoPerfil = $" basándome en tu historial de compras ({perfil.GenerosComprados})";
            }

            bool esInvitado = perfil == null;
            bool pidioSusGustos = ContieneAlguno(Normalizar(request.Mensaje), "mis gustos", "mi gusto", "favorit", "preferencia", "perfil");

            string etiquetasPerfil = string.Join(", ", generosFavoritos);
            string textoRespuesta;
            if (!recomendaciones.Any())
            {
                textoRespuesta = $"{saludoNombre}, por ahora no encontré funciones con asientos disponibles, pero puedes explorar toda nuestra cartelera.";
            }
            else if (esInvitado)
            {
                textoRespuesta = pidioSusGustos
                    ? "Hola, aún no has iniciado sesión para leer tus gustos guardados, pero aquí tienes las películas más populares con funciones disponibles ahora. Si inicias sesión, puedo recomendarte según tu perfil, o dime qué género prefieres:"
                    : "Hola, aquí tienes las películas más populares en cartelera con funciones disponibles:";
            }
            else if (sinCoincidenciasFavoritos)
            {
                textoRespuesta = $"{saludoNombre}, por el momento no tenemos funciones disponibles de tus géneros de perfil ({etiquetasPerfil}), pero estas son otras opciones destacadas en cartelera:";
            }
            else
            {
                textoRespuesta = $"{saludoNombre}, aquí tienes mis mejores recomendaciones en cartelera{contextoPerfil}:";
            }

            var respuesta = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "recomendar_pelicula",
                RespuestaTexto = textoRespuesta,
                SugerenciasRapidas = esInvitado
                    ? new List<string> { "Acción", "Comedia", "Plan en familia", "Horarios disponibles hoy" }
                    : new List<string> { "Horarios disponibles hoy", "Mis puntos", "Plan en familia", "Mi último boleto" }
            };

            foreach (var p in recomendaciones)
            {
                respuesta.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = p.Titulo,
                    Subtitulo = $"{p.Genero} · {p.DuracionMinutos} min · {p.Clasificacion} · Desde S/ {p.PrecioMinimo:F2}",
                    Descripcion = FormatearDescripcionPelicula(p),
                    ImagenUrl = p.PosterUrl,
                    TextoBoton = "Ver Funciones",
                    UrlAccion = $"/Cartelera/Detalle/{p.IdPelicula}"
                });
            }

            return respuesta;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirBusquedaPorGeneroAsync(WatsonWebhookRequestDTO request)
        {
            var genero = !string.IsNullOrWhiteSpace(request.Genero)
                ? request.Genero
                : ExtraerGenero(Normalizar(request.Mensaje));

            var peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                idUsuario: request.UserId,
                idCine: request.CineId,
                generoFiltro: genero)).ToList();

            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "buscar_por_genero",
                RespuestaTexto = peliculas.Any()
                    ? $"Estas son las películas de {genero} disponibles en cartelera:"
                    : $"Por el momento no tenemos funciones disponibles de {genero}, pero te invito a explorar otros estrenos en cartelera.",
                SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Plan en familia", "Horarios disponibles hoy", "Ver sedes" }
            };

            foreach (var p in peliculas)
            {
                resp.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = p.Titulo,
                    Subtitulo = $"{p.Genero} · {p.DuracionMinutos} min · {p.Clasificacion} · Desde S/ {p.PrecioMinimo:F2}",
                    Descripcion = FormatearDescripcionPelicula(p),
                    ImagenUrl = p.PosterUrl,
                    TextoBoton = "Ver Funciones",
                    UrlAccion = $"/Cartelera/Detalle/{p.IdPelicula}"
                });
            }

            return resp;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirRecomendacionPorPlanAsync(WatsonWebhookRequestDTO request)
        {
            var texto = Normalizar(request.Plan ?? request.Mensaje);
            string? clasificacion = null;
            string? genero = null;
            int? duracionMax = null;
            string etiquetaPlan = "tu plan de hoy";

            if (ContieneAlguno(texto, "nino", "niño", "familia", "familiar", "hijo", "infantil"))
            {
                clasificacion = "Apta";
                etiquetaPlan = "ir en familia o con niños (Apta para todos)";
            }
            else if (ContieneAlguno(texto, "corta", "rapida"))
            {
                duracionMax = 115;
                etiquetaPlan = "una película ágil (menos de 2 horas)";
            }
            else if (ContieneAlguno(texto, "pareja", "cita", "romantic"))
            {
                genero = "Comedia";
                etiquetaPlan = "un plan en pareja";
            }

            var peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                idUsuario: request.UserId,
                idCine: request.CineId,
                generoFiltro: genero,
                clasificacionFiltro: clasificacion,
                duracionMax: duracionMax)).ToList();

            // Si filtró por sede y no hubo resultados, reintentar en todas las sedes manteniendo el filtro del plan
            if (!peliculas.Any() && request.CineId.HasValue)
            {
                peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                    idUsuario: request.UserId,
                    generoFiltro: genero,
                    clasificacionFiltro: clasificacion,
                    duracionMax: duracionMax)).ToList();
            }

            bool esLogueado = request.UserId.HasValue && request.UserId.Value > 0;
            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "recomendar_por_plan",
                RespuestaTexto = peliculas.Any()
                    ? $"¡Buen plan! Para {etiquetaPlan} te sugiero estas opciones:"
                    : $"Por el momento no encontré funciones con asientos disponibles para {etiquetaPlan}, pero puedes revisar toda la cartelera.",
                SugerenciasRapidas = esLogueado
                    ? new List<string> { "Horarios disponibles hoy", "Recomiéndame según mis gustos", "Mis puntos" }
                    : new List<string> { "Horarios disponibles hoy", "Recomiéndame una película", "Acción", "Comedia" }
            };

            foreach (var p in peliculas)
            {
                resp.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = p.Titulo,
                    Subtitulo = $"{p.Genero} · {p.DuracionMinutos} min · {p.Clasificacion} · Desde S/ {p.PrecioMinimo:F2}",
                    Descripcion = FormatearDescripcionPelicula(p),
                    ImagenUrl = p.PosterUrl,
                    TextoBoton = "Ver Funciones",
                    UrlAccion = $"/Cartelera/Detalle/{p.IdPelicula}"
                });
            }

            return resp;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirHorariosDisponiblesAsync(WatsonWebhookRequestDTO request)
        {
            var horarios = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                tituloFiltro: request.TituloPelicula,
                idCine: request.CineId)).ToList();

            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "horarios_hoy",
                RespuestaTexto = horarios.Any()
                    ? "Estas son las próximas funciones con disponibilidad real de asientos:"
                    : "No encontré funciones próximas para ese filtro. Revisa toda la cartelera para ver otros días.",
                SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Ver sedes", "Mis puntos" }
            };

            foreach (var h in horarios)
            {
                resp.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = h.Titulo,
                    Subtitulo = $"{h.Cine} · Sala {h.NumeroSala} · {h.Horario:dd/MM HH:mm}",
                    Descripcion = $"S/ {h.PrecioUnitario:F2} · {h.AsientosLibres} butacas libres disponibles",
                    TextoBoton = "Elegir Asientos",
                    UrlAccion = $"/Venta/SeleccionarAsiento?idFuncion={h.IdFuncion}"
                });
            }

            return resp;
        }

        private WatsonWebhookResponseDTO ConstruirConsultaPuntos(PerfilCinefiloDTO? perfil, string saludoNombre)
        {
            if (perfil == null)
            {
                return new WatsonWebhookResponseDTO
                {
                    IntentDetectado = "consultar_puntos",
                    RespuestaTexto = "Con Puntos Cinerama acumulas 10 puntos por cada entrada comprada. Al juntar 100 pts obtienes 1 entrada 2D gratis, o puedes canjear múltiplos de 10 pts (S/ 1.00 de descuento). Inicia sesión para consultar tu saldo real.",
                    Tarjetas = new List<WatsonTarjetaDTO>
                    {
                        new()
                        {
                            Titulo = "Programa Puntos Cinerama",
                            Subtitulo = "100 pts = 1 Entrada Gratis | 10 pts = S/ 1.00",
                            Descripcion = "Inicia sesión o regístrate para ver tu saldo y canjear beneficios.",
                            TextoBoton = "Iniciar Sesión",
                            UrlAccion = "/Venta/Identificacion"
                        }
                    },
                    SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Horarios disponibles hoy", "Métodos de pago" }
                };
            }

            int pts = perfil.PuntosFidelizacion;
            int descuentoSoles = pts / 10;
            int faltanParaGratis = Math.Max(0, 100 - pts);
            string detalleAhorro = pts >= 100
                ? $"¡Ya te alcanza para canjear 1 Entrada 2D Gratis (100 pts) o hasta S/ {descuentoSoles}.00 de descuento!"
                : pts >= 10
                    ? $"Puedes usarlos ahora mismo por S/ {descuentoSoles}.00 de descuento, y solo te faltan {faltanParaGratis} pts para una entrada gratis."
                    : $"Te faltan {10 - pts} pts para tu primer descuento de S/ 1.00 y {faltanParaGratis} pts para una entrada gratis.";

            return new WatsonWebhookResponseDTO
            {
                IntentDetectado = "consultar_puntos",
                RespuestaTexto = $"{saludoNombre}, actualmente tienes {pts} Puntos Cinerama. {detalleAhorro}",
                Tarjetas = new List<WatsonTarjetaDTO>
                {
                    new()
                    {
                        Titulo = $"Saldo actual: {pts} pts",
                        Subtitulo = $"Equivalencia en descuento: S/ {descuentoSoles}.00",
                        Descripcion = "Revisa tu historial de compras y movimientos en Mi Cuenta.",
                        TextoBoton = "Ir a Mi Cuenta",
                        UrlAccion = "/Cuenta/MiCuenta"
                    }
                },
                SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Mi último boleto", "Horarios disponibles hoy" }
            };
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirUltimoBoletoAsync(int? userId, string saludoNombre)
        {
            if (!userId.HasValue || userId.Value <= 0)
            {
                return new WatsonWebhookResponseDTO
                {
                    IntentDetectado = "mi_ultimo_boleto",
                    RespuestaTexto = "Para recuperar y descargar tus boletos digitales vigentes, primero inicia sesión en tu cuenta Cinerama.",
                    Tarjetas = new List<WatsonTarjetaDTO>
                    {
                        new()
                        {
                            Titulo = "Recuperar mis Boletos",
                            Subtitulo = "Acceso a tus entradas vigentes en PDF + QR",
                            TextoBoton = "Iniciar Sesión",
                            UrlAccion = "/Venta/Identificacion"
                        }
                    },
                    SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Horarios disponibles hoy" }
                };
            }

            var boletos = (await _recomendacionRepository.ObtenerBoletosVigentesUsuarioAsync(userId.Value)).ToList();
            if (!boletos.Any())
            {
                return new WatsonWebhookResponseDTO
                {
                    IntentDetectado = "mi_ultimo_boleto",
                    RespuestaTexto = $"{saludoNombre}, no tienes boletos vigentes para funciones en curso o próximas. Puedes ver tu historial pasado en Mi Cuenta o elegir una película para hoy.",
                    Tarjetas = new List<WatsonTarjetaDTO>
                    {
                        new()
                        {
                            Titulo = "Historial de Compras",
                            Subtitulo = "Revisa tus funciones pasadas y puntos acumulados",
                            TextoBoton = "Ir a Mi Cuenta",
                            UrlAccion = "/Cuenta/MiCuenta"
                        }
                    },
                    SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Horarios disponibles hoy" }
                };
            }

            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "mi_ultimo_boleto",
                RespuestaTexto = boletos.Count == 1
                    ? $"{saludoNombre}, tienes 1 boleto vigente listo para descargar ({boletos[0].CodigoTicket}):"
                    : $"{saludoNombre}, tienes {boletos.Count} boletos vigentes para funciones que aún no terminan:",
                SugerenciasRapidas = new List<string> { "Mis puntos", "Recomiéndame una película" }
            };

            foreach (var boleto in boletos)
            {
                resp.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = $"{boleto.Pelicula} ({boleto.CodigoTicket})",
                    Subtitulo = $"{boleto.Cine} · {boleto.Sala} · {boleto.Horario:dd/MM/yyyy HH:mm}",
                    Descripcion = $"Monto pagado: S/ {boleto.MontoFinal:F2}",
                    TextoBoton = string.IsNullOrWhiteSpace(boleto.UrlPDF) ? "Ver en Mi Cuenta" : "Descargar PDF + QR",
                    UrlAccion = string.IsNullOrWhiteSpace(boleto.UrlPDF) ? "/Cuenta/MiCuenta" : boleto.UrlPDF
                });
            }

            return resp;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirListaSedesAsync()
        {
            var cines = (await _cineRepository.ListarCinesAsync(null)).Take(5).ToList();
            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "consultar_sedes",
                RespuestaTexto = cines.Any()
                    ? $"Contamos con {cines.Count} sedes destacadas listas para recibirte:"
                    : "Puedes consultar todas nuestras sedes en el filtro superior de la cartelera.",
                SugerenciasRapidas = new List<string> { "Horarios disponibles hoy", "Recomiéndame una película" }
            };

            foreach (var c in cines)
            {
                resp.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = c.Nombre,
                    Subtitulo = c.Ciudad,
                    Descripcion = c.Direccion,
                    TextoBoton = "Ver Cartelera",
                    UrlAccion = $"/Cartelera/Index?idCine={c.IdCine}&ciudad={Uri.EscapeDataString(c.Ciudad ?? "")}"
                });
            }

            return resp;
        }

        private static WatsonWebhookResponseDTO ConstruirSoporteCompra()
        {
            return new WatsonWebhookResponseDTO
            {
                IntentDetectado = "soporte_compra",
                RespuestaTexto = "Puedes comprar hasta 6 butacas por operación como invitado o cliente registrado. Aceptamos Tarjeta de crédito/débito, Yape/Plin y canje de Puntos Cinerama (100 pts = 1 entrada gratis o 10 pts = S/ 1.00). Al finalizar recibes tu boleto digital PDF con código QR.",
                SugerenciasRapidas = new List<string> { "Recomiéndame una película", "Mis puntos", "Horarios disponibles hoy" }
            };
        }

        private static WatsonWebhookResponseDTO ConstruirSaludo(PerfilCinefiloDTO? perfil, string saludoNombre)
        {
            string extra = perfil != null
                ? $" Tienes {perfil.PuntosFidelizacion} puntos acumulados."
                : "";

            return new WatsonWebhookResponseDTO
            {
                IntentDetectado = "saludo",
                RespuestaTexto = $"¡{saludoNombre}! Soy el Asistente Inteligente de Cinerama (IBM Watson).{extra} ¿En qué te ayudo hoy?",
                SugerenciasRapidas = perfil != null
                    ? new List<string>
                    {
                        "Recomiéndame una película",
                        "Horarios disponibles hoy",
                        "Mis puntos",
                        "Mi último boleto"
                    }
                    : new List<string>
                    {
                        "Recomiéndame una película",
                        "Plan en familia",
                        "Horarios disponibles hoy",
                        "Ver sedes"
                    }
            };
        }

        private static string? FormatearDescripcionPelicula(PeliculaRecomendadaDTO p)
        {
            if (p.NombreCine == null)
                return p.Sinopsis;

            string baseDesc = $"Próxima función: {p.ProximoHorario:dd/MM HH:mm} en {p.NombreCine}";
            if (p.AsientosLibresProximaFuncion.HasValue
                && p.AsientosLibresProximaFuncion.Value > 0
                && p.AsientosLibresProximaFuncion.Value <= 10)
            {
                string etiquetaButacas = p.AsientosLibresProximaFuncion.Value == 1
                    ? "¡Última butaca!"
                    : $"¡Últimas {p.AsientosLibresProximaFuncion.Value} butacas!";
                return $"{baseDesc} · {etiquetaButacas}";
            }

            return baseDesc;
        }

        private static List<string> ExtraerListaGeneros(string? generosTexto)
        {
            if (string.IsNullOrWhiteSpace(generosTexto)) return new List<string>();
            return generosTexto
                .Split(new[] { ',', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(g => g.Trim())
                .Where(g => !string.IsNullOrWhiteSpace(g))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool CoincideConGeneros(string? generoPelicula, List<string> generosFavoritos)
        {
            if (string.IsNullOrWhiteSpace(generoPelicula) || !generosFavoritos.Any()) return false;
            var peliculaNorm = Normalizar(generoPelicula);
            return generosFavoritos.Any(fav => peliculaNorm.Contains(Normalizar(fav)));
        }

        private static string? LimpiarGeneroFiltro(string? genero)
        {
            if (string.IsNullOrWhiteSpace(genero)) return null;
            var norm = Normalizar(genero);
            if (ContieneAlguno(norm, "todos", "cualquier", "favorito", "gusto", "preferid", "ningun", "general"))
                return null;
            return genero.Trim();
        }

        private static string? ExtraerGenero(string textoNormalizado)
        {
            foreach (var g in GenerosConocidos)
            {
                var gNorm = Normalizar(g);
                if (textoNormalizado.Contains(gNorm)) return g;
            }
            if (textoNormalizado.Contains("miedo") || textoNormalizado.Contains("susto")) return "Terror";
            if (textoNormalizado.Contains("risa") || textoNormalizado.Contains("gracios")) return "Comedia";
            if (textoNormalizado.Contains("sci-fi") || textoNormalizado.Contains("espacio")) return "Ciencia Ficción";
            return null;
        }

        private static bool ContieneAlguno(string texto, params string[] palabras)
            => palabras.Any(p => texto.Contains(Normalizar(p)));

        private static string Normalizar(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return string.Empty;
            return texto.Trim().ToLowerInvariant()
                .Replace("á", "a").Replace("é", "e").Replace("í", "i")
                .Replace("ó", "o").Replace("ú", "u");
        }
    }
}
