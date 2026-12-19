using System.Text.RegularExpressions;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;

namespace CineramaWebApp.Services
{
    public class RecomendacionService : IRecomendacionService
    {
        public const int UmbralPocasButacas = 15;

        private readonly IRecomendacionRepository _recomendacionRepository;
        private readonly ICineRepository _cineRepository;
        private readonly ICarteleraRepository? _carteleraRepository;

        private static readonly string[] GenerosConocidos =
        {
            "Acción", "Aventura", "Animación", "Ciencia Ficción", "Comedia",
            "Drama", "Fantasía", "Suspenso", "Terror", "Romance"
        };

        public RecomendacionService(
            IRecomendacionRepository recomendacionRepository,
            ICineRepository cineRepository,
            ICarteleraRepository? carteleraRepository = null)
        {
            _recomendacionRepository = recomendacionRepository;
            _cineRepository = cineRepository;
            _carteleraRepository = carteleraRepository;
        }

        public string DetectarIntencionLocal(string? texto)
        {
            var limpio = LimpiarContextoDeMensaje(texto);
            var t = Normalizar(limpio);
            if (string.IsNullOrWhiteSpace(t)) return "saludo";

            if (EsSolicitudMejorAsiento(limpio))
                return "recomendar_asiento";

            if (ContieneAlguno(t, "boleto", "entrada", "ticket", "pdf", "qr", "ultima compra", "mi compra"))
                return "mi_ultimo_boleto";

            if (ContieneAlguno(t, "punto", "canje", "descuento", "gratis", "fideliza", "ahorr", "cuanto me alcanza"))
                return "consultar_puntos";

            if (ContieneAlguno(t, "horario", "funcion", "asiento", "butaca", "libre", "disponib", "hoy a las"))
                return "horarios_hoy";

            if (ContieneAlguno(t, "donde queda", "direccion", "ubicacion", "cuales son las sedes", "ver sedes", "que cines hay", "lista de sedes", "sedes de cinerama"))
                return "consultar_sedes";

            if (ContieneAlguno(t, "sede", "cine") && !ContieneAlguno(t, "recomiend", "pelicula", "ver hoy", "estreno", "horario", "funcion", "asiento", "butaca", "plan", "terror", "accion", "comedia", "drama", "animacion"))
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

            // Extraer cineId o ciudad del contexto interno si vinieron incrustados en el mensaje
            var matchCineId = !string.IsNullOrWhiteSpace(request.Mensaje)
                ? Regex.Match(request.Mensaje, @"cineId\s*=\s*(\d+)", RegexOptions.IgnoreCase)
                : Match.Empty;
            if ((!request.CineId.HasValue || request.CineId.Value <= 0)
                && matchCineId.Success
                && int.TryParse(matchCineId.Groups[1].Value, out int parsedCineId)
                && parsedCineId > 0)
            {
                request.CineId = parsedCineId;
            }

            var matchCiudad = !string.IsNullOrWhiteSpace(request.Mensaje)
                ? Regex.Match(request.Mensaje, @"ciudad\s*=\s*([^,\]]+)", RegexOptions.IgnoreCase)
                : Match.Empty;
            if (string.IsNullOrWhiteSpace(request.Ciudad) && matchCiudad.Success)
            {
                request.Ciudad = matchCiudad.Groups[1].Value.Trim();
            }

            PerfilCinefiloDTO? perfil = null;
            if (request.UserId.HasValue && request.UserId.Value > 0)
            {
                perfil = await _recomendacionRepository.ObtenerPerfilCinefiloAsync(request.UserId.Value);
            }

            string saludoNombre = !string.IsNullOrWhiteSpace(perfil?.PrimerNombre)
                ? $"Hola {perfil.PrimerNombre.Split(' ')[0]}"
                : "Hola";

            // Si el mensaje del usuario pide explícitamente recomendar el mejor asiento o pre-seleccionar butacas,
            // atenderlo directo aunque IBM watsonx Orchestrate haya enviado otra intención del catálogo actual.
            var mensajeSinContexto = LimpiarContextoDeMensaje(request.Mensaje);
            if (intent is not ("recomendar_asiento" or "mejor_asiento" or "reserva_rapida")
                && EsSolicitudMejorAsiento(mensajeSinContexto))
            {
                intent = "recomendar_asiento";
            }

            // Resolver ubicación explícita (ciudad o sede mencionada en el mensaje o recibida desde el filtro web)
            var ubicacion = await ResolverUbicacionAsync(request, mensajeSinContexto);
            if (ubicacion.IdCineFiltro.HasValue)
            {
                request.CineId = ubicacion.IdCineFiltro.Value;
            }
            if (!string.IsNullOrWhiteSpace(ubicacion.CiudadFiltro))
            {
                request.Ciudad = ubicacion.CiudadFiltro;
            }

            // Si el usuario solo dijo su ciudad/sede (ej. "estoy en Lima") y cayó en saludo/consultar_sedes sin pedir otra cosa,
            // pasar directo a recomendar películas en esa ciudad/sede.
            if (ubicacion.EsExplicita && intent is "saludo")
            {
                intent = "recomendar_pelicula";
            }

            return intent switch
            {
                "recomendar_asiento" or "mejor_asiento" or "reserva_rapida" =>
                    await ConstruirRecomendacionMejorAsientoAsync(request, perfil, saludoNombre, mensajeSinContexto, ubicacion),

                "recomendar_pelicula" or "que_ver_hoy" or "estrenos_mi_gusto" =>
                    await ConstruirRecomendacionPersonalizadaAsync(request, perfil, saludoNombre, ubicacion),

                "buscar_por_genero" =>
                    await ConstruirBusquedaPorGeneroAsync(request, perfil, ubicacion),

                "recomendar_por_plan" =>
                    await ConstruirRecomendacionPorPlanAsync(request, perfil, ubicacion),

                "horarios_hoy" or "disponibilidad_sala" =>
                    await ConstruirHorariosDisponiblesAsync(request, perfil, ubicacion, mensajeSinContexto),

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
            string saludoNombre,
            UbicacionFiltro ubicacion)
        {
            // Evitar que valores genéricos enviados por el LLM (ej. "favoritos", "todos") bloqueen el filtro SQL
            string? generoFiltro = LimpiarGeneroFiltro(request.Genero);
            int? idCine = request.CineId ?? perfil?.SedeHabitual;
            int? idCineEnlace = idCine;
            var generosFavoritos = ExtraerListaGeneros(perfil?.GenerosPreferidos)
                .Concat(ExtraerListaGeneros(perfil?.GenerosDescubiertos))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            bool sinCoincidenciasFavoritos = false;

            var recomendaciones = (await _recomendacionRepository.RecomendarPeliculasAsync(
                idUsuario: request.UserId,
                idCine: idCine,
                generoFiltro: generoFiltro)).ToList();

            // Si la ubicación NO fue explícita en el mensaje/filtro y la sede habitual no arrojó resultados,
            // reintentar en todas las sedes conservando idUsuario. Si SÍ pidió una ciudad/sede explícita, respetarla.
            if (!recomendaciones.Any() && !ubicacion.EsExplicita && request.UserId.HasValue && request.UserId.Value > 0)
            {
                idCineEnlace = null;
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

                    // Si en su sede habitual no hay funciones de esos géneros (y no fijó ciudad explícita), buscar en cualquier sede
                    if (!porGenero.Any() && idCine.HasValue && !ubicacion.EsExplicita)
                    {
                        idCineEnlace = null;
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
                    if (!recomendaciones.Any() && !ubicacion.EsExplicita)
                    {
                        idCineEnlace = null;
                        recomendaciones = (await _recomendacionRepository.RecomendarPeliculasAsync()).ToList();
                    }
                }
            }
            else if (!recomendaciones.Any() && !ubicacion.EsExplicita)
            {
                idCineEnlace = null;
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
            string sufijoUbicacion = ubicacion.EsExplicita && !string.IsNullOrWhiteSpace(ubicacion.EtiquetaTexto)
                ? $" en {ubicacion.EtiquetaTexto}"
                : "";

            string etiquetasPerfil = string.Join(", ", generosFavoritos);
            string textoRespuesta;
            if (!recomendaciones.Any())
            {
                textoRespuesta = ubicacion.EsExplicita && !string.IsNullOrWhiteSpace(ubicacion.EtiquetaTexto)
                    ? $"{saludoNombre}, por ahora no encontré funciones con asientos disponibles en {ubicacion.EtiquetaTexto}, pero puedes explorar toda nuestra cartelera."
                    : $"{saludoNombre}, por ahora no encontré funciones con asientos disponibles, pero puedes explorar toda nuestra cartelera.";
            }
            else if (esInvitado)
            {
                textoRespuesta = pidioSusGustos
                    ? $"Hola, aún no has iniciado sesión para leer tus gustos guardados, pero aquí tienes las películas más populares con funciones disponibles{sufijoUbicacion}. Si inicias sesión, puedo recomendarte según tu perfil, o dime qué género prefieres:"
                    : $"Hola, aquí tienes las películas más populares en cartelera con funciones disponibles{sufijoUbicacion}:";
            }
            else if (sinCoincidenciasFavoritos)
            {
                textoRespuesta = $"{saludoNombre}, por el momento no tenemos funciones disponibles{sufijoUbicacion} de tus géneros de perfil ({etiquetasPerfil}), pero estas son otras opciones destacadas en cartelera:";
            }
            else
            {
                textoRespuesta = $"{saludoNombre}, aquí tienes mis mejores recomendaciones en cartelera{sufijoUbicacion}{contextoPerfil}:";
            }

            bool haySalaConPocas = recomendaciones.Any(p =>
                p.AsientosLibresProximaFuncion.HasValue
                && p.AsientosLibresProximaFuncion.Value > 0
                && p.AsientosLibresProximaFuncion.Value <= UmbralPocasButacas);
            if (haySalaConPocas)
            {
                textoRespuesta += " ¡Ojo, en alguna de estas próximas funciones ya quedan pocas butacas disponibles!";
            }

            var respuesta = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "recomendar_pelicula",
                RespuestaTexto = textoRespuesta,
                SugerenciasRapidas = esInvitado
                    ? new List<string> { "Recomiéndame el mejor asiento", "Acción", "Plan en familia", "Horarios disponibles hoy" }
                    : new List<string> { "Recomiéndame el mejor asiento", "Horarios disponibles hoy", "Mis puntos", "Plan en familia" }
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
                    UrlAccion = ConstruirUrlDetallePelicula(p.IdPelicula, idCineEnlace, ubicacion.CiudadFiltro)
                });
            }

            return respuesta;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirBusquedaPorGeneroAsync(
            WatsonWebhookRequestDTO request,
            PerfilCinefiloDTO? perfil,
            UbicacionFiltro ubicacion)
        {
            var genero = !string.IsNullOrWhiteSpace(request.Genero)
                ? request.Genero
                : ExtraerGenero(Normalizar(request.Mensaje));

            int? idCine = request.CineId ?? perfil?.SedeHabitual;
            int? idCineEnlace = idCine;

            var peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                idUsuario: request.UserId,
                idCine: idCine,
                generoFiltro: genero)).ToList();

            if (!peliculas.Any() && idCine.HasValue && !ubicacion.EsExplicita)
            {
                idCineEnlace = null;
                peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                    idUsuario: request.UserId,
                    generoFiltro: genero)).ToList();
            }

            bool hayPocasPorGenero = peliculas.Any(p =>
                p.AsientosLibresProximaFuncion.HasValue
                && p.AsientosLibresProximaFuncion.Value > 0
                && p.AsientosLibresProximaFuncion.Value <= UmbralPocasButacas);

            string sufijoUbicacion = ubicacion.EsExplicita && !string.IsNullOrWhiteSpace(ubicacion.EtiquetaTexto)
                ? $" en {ubicacion.EtiquetaTexto}"
                : "";

            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "buscar_por_genero",
                RespuestaTexto = peliculas.Any()
                    ? $"Estas son las películas de {genero} disponibles en cartelera{sufijoUbicacion}:{(hayPocasPorGenero ? " ¡Atención, en alguna función ya quedan pocas butacas!" : "")}"
                    : $"Por el momento no tenemos funciones disponibles de {genero}{sufijoUbicacion}, pero te invito a explorar otros estrenos en cartelera.",
                SugerenciasRapidas = new List<string> { "Recomiéndame el mejor asiento", "Recomiéndame una película", "Plan en familia", "Horarios disponibles hoy" }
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
                    UrlAccion = ConstruirUrlDetallePelicula(p.IdPelicula, idCineEnlace, ubicacion.CiudadFiltro)
                });
            }

            return resp;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirRecomendacionPorPlanAsync(
            WatsonWebhookRequestDTO request,
            PerfilCinefiloDTO? perfil,
            UbicacionFiltro ubicacion)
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

            int? idCine = request.CineId ?? perfil?.SedeHabitual;
            int? idCineEnlace = idCine;
            var peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                idUsuario: request.UserId,
                idCine: idCine,
                generoFiltro: genero,
                clasificacionFiltro: clasificacion,
                duracionMax: duracionMax)).ToList();

            // Si filtró por sede habitual (no explícita) y no hubo resultados, reintentar en todas las sedes manteniendo el filtro del plan
            if (!peliculas.Any() && idCine.HasValue && !ubicacion.EsExplicita)
            {
                idCineEnlace = null;
                peliculas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                    idUsuario: request.UserId,
                    generoFiltro: genero,
                    clasificacionFiltro: clasificacion,
                    duracionMax: duracionMax)).ToList();
            }

            bool esLogueado = request.UserId.HasValue && request.UserId.Value > 0;
            bool hayPocasPorPlan = peliculas.Any(p =>
                p.AsientosLibresProximaFuncion.HasValue
                && p.AsientosLibresProximaFuncion.Value > 0
                && p.AsientosLibresProximaFuncion.Value <= UmbralPocasButacas);
            string sufijoUbicacion = ubicacion.EsExplicita && !string.IsNullOrWhiteSpace(ubicacion.EtiquetaTexto)
                ? $" en {ubicacion.EtiquetaTexto}"
                : "";

            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "recomendar_por_plan",
                RespuestaTexto = peliculas.Any()
                    ? $"¡Buen plan! Para {etiquetaPlan}{sufijoUbicacion} te sugiero estas opciones:{(hayPocasPorPlan ? " ¡Ojo, en alguna sala ya quedan pocas butacas!" : "")}"
                    : $"Por el momento no encontré funciones con asientos disponibles{sufijoUbicacion} para {etiquetaPlan}, pero puedes revisar toda la cartelera.",
                SugerenciasRapidas = esLogueado
                    ? new List<string> { "Recomiéndame el mejor asiento", "Horarios disponibles hoy", "Recomiéndame según mis gustos", "Mis puntos" }
                    : new List<string> { "Recomiéndame el mejor asiento", "Horarios disponibles hoy", "Recomiéndame una película", "Acción" }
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
                    UrlAccion = ConstruirUrlDetallePelicula(p.IdPelicula, idCineEnlace, ubicacion.CiudadFiltro)
                });
            }

            return resp;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirHorariosDisponiblesAsync(
            WatsonWebhookRequestDTO request,
            PerfilCinefiloDTO? perfil,
            UbicacionFiltro ubicacion,
            string mensajeSinContexto)
        {
            int? idCine = request.CineId ?? perfil?.SedeHabitual;
            var franja = ExtraerFranjaHoraria(mensajeSinContexto);

            var horarios = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                tituloFiltro: request.TituloPelicula,
                idCine: idCine))
                .Where(h => h.AsientosLibres > 0)
                .ToList();

            if (!horarios.Any() && idCine.HasValue && !ubicacion.EsExplicita)
            {
                horarios = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                    tituloFiltro: request.TituloPelicula,
                    idCine: null))
                    .Where(h => h.AsientosLibres > 0)
                    .ToList();
            }

            if (franja.HasValue)
            {
                horarios = horarios
                    .Where(h => h.Horario.Hour >= franja.Value.HoraMin && h.Horario.Hour <= franja.Value.HoraMax)
                    .ToList();
            }

            horarios = horarios.Take(5).ToList();

            bool hayPocasButacas = horarios.Any(h => h.AsientosLibres <= UmbralPocasButacas);
            string sufijoUbicacion = ubicacion.EsExplicita && !string.IsNullOrWhiteSpace(ubicacion.EtiquetaTexto)
                ? $" en {ubicacion.EtiquetaTexto}"
                : "";
            string sufijoFranja = franja.HasValue ? $" {franja.Value.Etiqueta}" : "";
            string avisoPocas = hayPocasButacas
                ? " ⚠️ ¡Atención! En las salas marcadas ya quedan pocas butacas disponibles, te sugiero reservar pronto:"
                : ":";

            var resp = new WatsonWebhookResponseDTO
            {
                IntentDetectado = "horarios_hoy",
                RespuestaTexto = horarios.Any()
                    ? $"Estas son las próximas funciones{sufijoFranja} con disponibilidad real de asientos{sufijoUbicacion}{avisoPocas}"
                    : $"No encontré funciones próximas{sufijoFranja} con butacas libres{sufijoUbicacion} para ese filtro. Revisa toda la cartelera para ver otros días.",
                SugerenciasRapidas = new List<string> { "Recomiéndame el mejor asiento", "Recomiéndame una película", "Ver sedes", "Mis puntos" }
            };

            foreach (var h in horarios)
            {
                string textoDisponibilidad = h.AsientosLibres <= UmbralPocasButacas
                    ? (h.AsientosLibres == 1
                        ? "⚠️ ¡Queda solo 1 última butaca!"
                        : $"⚠️ ¡Quedan pocas butacas! (solo {h.AsientosLibres} libres)")
                    : $"{h.AsientosLibres} butacas libres disponibles";

                resp.Tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = h.Titulo,
                    Subtitulo = $"{h.Cine} · Sala {h.NumeroSala} · {h.Horario:dd/MM HH:mm}",
                    Descripcion = $"S/ {h.PrecioUnitario:F2} · {textoDisponibilidad}",
                    TextoBoton = "Elegir Asientos",
                    UrlAccion = $"/Venta/SeleccionarAsiento?idFuncion={h.IdFuncion}"
                });
            }

            return resp;
        }

        private async Task<WatsonWebhookResponseDTO> ConstruirRecomendacionMejorAsientoAsync(
            WatsonWebhookRequestDTO request,
            PerfilCinefiloDTO? perfil,
            string saludoNombre,
            string mensajeSinContexto,
            UbicacionFiltro ubicacion)
        {
            int cantidad = ExtraerCantidadAsientos(mensajeSinContexto);
            int? idCine = request.CineId ?? perfil?.SedeHabitual;
            var franja = ExtraerFranjaHoraria(mensajeSinContexto);
            string? tituloExplicito = LimpiarTituloPelicula(request.TituloPelicula)
                ?? ExtraerTituloPeliculaConocido(mensajeSinContexto);
            string? clasificacionPlan = ContieneAlguno(Normalizar(request.Plan ?? mensajeSinContexto), "nino", "niño", "familia", "familiar", "hijo", "infantil")
                ? "Apta"
                : null;

            var horariosCandidatos = new List<HorarioDisponibleDTO>();
            string? posterPelicula = null;
            bool elegidaPorPerfil = false;

            if (!string.IsNullOrWhiteSpace(tituloExplicito))
            {
                horariosCandidatos = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                    tituloFiltro: tituloExplicito,
                    idCine: idCine))
                    .Where(h => h.AsientosLibres >= cantidad)
                    .ToList();

                if (!horariosCandidatos.Any() && idCine.HasValue && !ubicacion.EsExplicita)
                {
                    horariosCandidatos = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                        tituloFiltro: tituloExplicito,
                        idCine: null))
                        .Where(h => h.AsientosLibres >= cantidad)
                        .ToList();
                }
            }
            else
            {
                // Si no indicó película, elegimos la mejor película para su perfil (o plan familiar si lo pidió, o la más popular)
                var generosFavoritos = ExtraerListaGeneros(perfil?.GenerosPreferidos)
                    .Concat(ExtraerListaGeneros(perfil?.GenerosDescubiertos))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var recomendadas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                    idUsuario: request.UserId,
                    idCine: idCine,
                    generoFiltro: LimpiarGeneroFiltro(request.Genero),
                    clasificacionFiltro: clasificacionPlan)).ToList();

                if (!recomendadas.Any() && idCine.HasValue && !ubicacion.EsExplicita)
                {
                    recomendadas = (await _recomendacionRepository.RecomendarPeliculasAsync(
                        idUsuario: request.UserId,
                        generoFiltro: LimpiarGeneroFiltro(request.Genero),
                        clasificacionFiltro: clasificacionPlan)).ToList();
                }

                if (generosFavoritos.Any() && clasificacionPlan == null)
                {
                    var afines = recomendadas.Where(p => CoincideConGeneros(p.Genero, generosFavoritos)).ToList();
                    if (afines.Any())
                    {
                        recomendadas = afines;
                        elegidaPorPerfil = true;
                    }
                }

                var mejorPelicula = recomendadas.FirstOrDefault();
                if (mejorPelicula != null)
                {
                    posterPelicula = mejorPelicula.PosterUrl;
                    horariosCandidatos = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                        tituloFiltro: mejorPelicula.Titulo,
                        idCine: idCine))
                        .Where(h => h.AsientosLibres >= cantidad)
                        .ToList();

                    if (!horariosCandidatos.Any() && idCine.HasValue && !ubicacion.EsExplicita)
                    {
                        horariosCandidatos = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                            tituloFiltro: mejorPelicula.Titulo,
                            idCine: null))
                            .Where(h => h.AsientosLibres >= cantidad)
                            .ToList();
                    }
                }

                if (!horariosCandidatos.Any())
                {
                    horariosCandidatos = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync(
                        tituloFiltro: null,
                        idCine: idCine))
                        .Where(h => h.AsientosLibres >= cantidad)
                        .ToList();

                    if (!horariosCandidatos.Any() && idCine.HasValue && !ubicacion.EsExplicita)
                    {
                        horariosCandidatos = (await _recomendacionRepository.ObtenerHorariosDisponiblesHoyAsync())
                            .Where(h => h.AsientosLibres >= cantidad)
                            .ToList();
                    }
                }
            }

            if (franja.HasValue && horariosCandidatos.Any())
            {
                var enFranja = horariosCandidatos
                    .Where(h => h.Horario.Hour >= franja.Value.HoraMin && h.Horario.Hour <= franja.Value.HoraMax)
                    .ToList();
                if (enFranja.Any())
                {
                    horariosCandidatos = enFranja;
                }
            }

            if (!horariosCandidatos.Any())
            {
                return new WatsonWebhookResponseDTO
                {
                    IntentDetectado = "recomendar_asiento",
                    RespuestaTexto = $"{saludoNombre}, no encontré funciones próximas con al menos {cantidad} {(cantidad == 1 ? "butaca libre" : "butacas libres")}. Prueba con otra película o revisa la cartelera completa.",
                    SugerenciasRapidas = new List<string> { "Horarios disponibles hoy", "Recomiéndame una película", "Ver sedes" }
                };
            }

            var tarjetas = new List<WatsonTarjetaDTO>();
            (List<AsientoMapaDTO> Asientos, bool SonContiguos, string DescripcionZona)? primeraSugerencia = null;
            HorarioDisponibleDTO? primeraFuncion = null;
            int libresPrimeraFuncion = 0;
            bool algunaSalaConPocas = false;

            foreach (var h in horariosCandidatos.Take(3))
            {
                List<AsientoMapaDTO> mapa;
                if (_carteleraRepository != null)
                {
                    mapa = (await _carteleraRepository.ObtenerMapaAsientosAsync(h.IdFuncion)).ToList();
                }
                else
                {
                    mapa = GenerarMapaEstandarFallback();
                }

                int libresReales = mapa.Any() ? mapa.Count(a => !a.Ocupado) : h.AsientosLibres;
                if (libresReales < cantidad)
                    continue;

                var sugerencia = SugerirMejoresAsientos(mapa, cantidad);
                if (!sugerencia.Asientos.Any())
                    continue;

                if (primeraSugerencia == null)
                {
                    primeraSugerencia = sugerencia;
                    primeraFuncion = h;
                    libresPrimeraFuncion = libresReales;
                }

                bool quedanPocas = libresReales <= UmbralPocasButacas;
                if (quedanPocas)
                    algunaSalaConPocas = true;

                string codigosUrl = string.Join(",", sugerencia.Asientos.Select(a => $"{a.Fila}{a.Numero}"));
                string codigosLegibles = string.Join(", ", sugerencia.Asientos.Select(a => $"{a.Fila}-{a.Numero}"));
                decimal montoTotal = h.PrecioUnitario * sugerencia.Asientos.Count;

                string detalleButacasLibres = quedanPocas
                    ? (libresReales == 1
                        ? "⚠️ ¡Última butaca en la sala!"
                        : $"⚠️ ¡Quedan pocas butacas! (solo {libresReales} libres)")
                    : $"{libresReales} butacas libres";

                string notaContiguos = !sugerencia.SonContiguos && cantidad > 1
                    ? " · Butacas cercanas (ya no quedan seguidas)"
                    : "";

                tarjetas.Add(new WatsonTarjetaDTO
                {
                    Titulo = $"{h.Titulo} · {(sugerencia.Asientos.Count == 1 ? "Mejor butaca" : "Mejores butacas")}: {codigosLegibles}",
                    Subtitulo = $"{h.Cine} · Sala {h.NumeroSala} · {h.Horario:dd/MM HH:mm}",
                    Descripcion = $"{sugerencia.DescripcionZona}{notaContiguos} · Total ({sugerencia.Asientos.Count}): S/ {montoTotal:F2} · {detalleButacasLibres}",
                    ImagenUrl = posterPelicula,
                    TextoBoton = sugerencia.Asientos.Count == 1
                        ? $"Pre-seleccionar {codigosUrl}"
                        : $"Pre-seleccionar {codigosUrl}",
                    UrlAccion = $"/Venta/SeleccionarAsientos?idFuncion={h.IdFuncion}&asientos={Uri.EscapeDataString(codigosUrl)}"
                });
            }

            if (!tarjetas.Any() || primeraSugerencia == null || primeraFuncion == null)
            {
                return new WatsonWebhookResponseDTO
                {
                    IntentDetectado = "recomendar_asiento",
                    RespuestaTexto = $"{saludoNombre}, las funciones más próximas ya no cuentan con {cantidad} {(cantidad == 1 ? "butaca libre" : "butacas libres")}. Te sugiero revisar otros horarios.",
                    SugerenciasRapidas = new List<string> { "Horarios disponibles hoy", "Recomiéndame una película" }
                };
            }

            string codigosTop = string.Join(", ", primeraSugerencia.Value.Asientos.Select(a => $"{a.Fila}-{a.Numero}"));
            string motivoPelicula = elegidaPorPerfil ? " según tu perfil cinéfilo" : "";
            string etiquetaCantidad = cantidad == 1 ? "1 entrada" : $"{cantidad} entradas";

            string textoPrincipal = $"{saludoNombre}, para {etiquetaCantidad} te recomiendo {(cantidad == 1 ? "la butaca" : "las butacas")} {codigosTop} ({primeraSugerencia.Value.DescripcionZona}) para ver \"{primeraFuncion.Titulo}\"{motivoPelicula} en {primeraFuncion.Cine} (Sala {primeraFuncion.NumeroSala}, {primeraFuncion.Horario:dd/MM HH:mm}). Al abrir el enlace ya aparecerán pre-marcadas en el mapa.";

            if (libresPrimeraFuncion <= UmbralPocasButacas)
            {
                textoPrincipal += $" ⚠️ ¡Atención! En esa sala quedan pocas butacas disponibles (solo {libresPrimeraFuncion} libres), te sugiero confirmarlas pronto.";
            }
            else if (algunaSalaConPocas)
            {
                textoPrincipal += " ⚠️ ¡Ojo! En alguna de las salas sugeridas ya quedan pocas butacas disponibles.";
            }

            if (perfil != null && perfil.PuntosFidelizacion >= 100)
            {
                textoPrincipal += $" Además, tienes {perfil.PuntosFidelizacion} Puntos Cinerama: ¡puedes canjear 1 Entrada 2D Gratis en el pago!";
            }

            return new WatsonWebhookResponseDTO
            {
                IntentDetectado = "recomendar_asiento",
                RespuestaTexto = textoPrincipal,
                Tarjetas = tarjetas,
                SugerenciasRapidas = new List<string>
                {
                    cantidad == 1 ? "Resérvame 2 entradas con mejor asiento" : "Mejor asiento para 1 persona",
                    "Horarios disponibles hoy",
                    "Recomiéndame una película"
                }
            };
        }

        public static (List<AsientoMapaDTO> Asientos, bool SonContiguos, string DescripcionZona) SugerirMejoresAsientos(
            IReadOnlyList<AsientoMapaDTO> mapa,
            int cantidad)
        {
            cantidad = Math.Clamp(cantidad, 1, 6);
            if (mapa == null || mapa.Count == 0)
                return (new List<AsientoMapaDTO>(), false, "Zona central");

            var filasOrdenadas = mapa
                .Select(a => a.Fila)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int totalFilas = Math.Max(1, filasOrdenadas.Count);
            // Fila acústica y visual ideal en cine: ~58-62% desde la pantalla (en 8 filas A..H => E / F)
            double indiceFilaIdeal = (totalFilas - 1) * 0.58;

            double mejorPuntaje = double.MaxValue;
            List<AsientoMapaDTO>? mejorBloque = null;
            int mejorIndiceFila = 0;
            double mejorDistColumna = 0;

            for (int idxFila = 0; idxFila < filasOrdenadas.Count; idxFila++)
            {
                string letraFila = filasOrdenadas[idxFila];
                var asientosFila = mapa
                    .Where(a => string.Equals(a.Fila, letraFila, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(a => a.Numero)
                    .ToList();

                if (asientosFila.Count < cantidad)
                    continue;

                int minCol = asientosFila.First().Numero;
                int maxCol = asientosFila.Last().Numero;
                double centroCol = (minCol + maxCol) / 2.0;

                double penalidadFila = Math.Abs(idxFila - indiceFilaIdeal) * 2.8;
                // Penalización extra para las primeras 2 filas muy pegadas a la pantalla
                if (totalFilas >= 5 && idxFila == 0) penalidadFila += 4.0;
                else if (totalFilas >= 5 && idxFila == 1) penalidadFila += 1.8;

                for (int i = 0; i <= asientosFila.Count - cantidad; i++)
                {
                    var bloque = asientosFila.GetRange(i, cantidad);
                    if (bloque.Any(a => a.Ocupado))
                        continue;

                    bool esContiguo = true;
                    for (int k = 1; k < bloque.Count; k++)
                    {
                        if (bloque[k].Numero != bloque[k - 1].Numero + 1)
                        {
                            esContiguo = false;
                            break;
                        }
                    }

                    if (!esContiguo)
                        continue;

                    double promedioCol = bloque.Average(a => a.Numero);
                    double distCentro = Math.Abs(promedioCol - centroCol);
                    double puntaje = penalidadFila + distCentro;

                    if (puntaje < mejorPuntaje)
                    {
                        mejorPuntaje = puntaje;
                        mejorBloque = bloque;
                        mejorIndiceFila = idxFila;
                        mejorDistColumna = distCentro;
                    }
                }
            }

            if (mejorBloque != null)
            {
                string zona = ClasificarZonaSala(mejorIndiceFila, totalFilas, mejorDistColumna);
                return (mejorBloque, true, zona);
            }

            // Fallback cuando la sala tiene pocos asientos sueltos y ya no quedan N seguidos en la misma fila
            var libresPuntuados = new List<(AsientoMapaDTO Asiento, double Puntaje, int IdxFila, double DistCol)>();
            for (int idxFila = 0; idxFila < filasOrdenadas.Count; idxFila++)
            {
                string letraFila = filasOrdenadas[idxFila];
                var asientosFila = mapa
                    .Where(a => string.Equals(a.Fila, letraFila, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(a => a.Numero)
                    .ToList();
                if (!asientosFila.Any()) continue;

                double centroCol = (asientosFila.First().Numero + asientosFila.Last().Numero) / 2.0;
                double penalidadFila = Math.Abs(idxFila - indiceFilaIdeal) * 2.8
                    + (totalFilas >= 5 && idxFila == 0 ? 4.0 : 0.0);

                foreach (var a in asientosFila.Where(x => !x.Ocupado))
                {
                    double distCol = Math.Abs(a.Numero - centroCol);
                    libresPuntuados.Add((a, penalidadFila + distCol, idxFila, distCol));
                }
            }

            var seleccionadosSueltos = libresPuntuados
                .OrderBy(x => x.Puntaje)
                .Take(cantidad)
                .OrderBy(x => x.Asiento.Fila)
                .ThenBy(x => x.Asiento.Numero)
                .ToList();

            if (!seleccionadosSueltos.Any())
                return (new List<AsientoMapaDTO>(), false, "Sin disponibilidad");

            string zonaFallback = ClasificarZonaSala(
                (int)Math.Round(seleccionadosSueltos.Average(x => x.IdxFila)),
                totalFilas,
                seleccionadosSueltos.Average(x => x.DistCol));

            return (seleccionadosSueltos.Select(x => x.Asiento).ToList(), seleccionadosSueltos.Count == 1, zonaFallback);
        }

        private static string ClasificarZonaSala(int idxFila, int totalFilas, double distCentroColumna)
        {
            double ratioFila = totalFilas <= 1 ? 0.5 : (double)idxFila / (totalFilas - 1);
            bool centrado = distCentroColumna <= 3.5;

            if (ratioFila >= 0.38 && ratioFila <= 0.75 && centrado)
                return "Zona central ideal (mejor ángulo visual y sonido)";
            if (ratioFila >= 0.38 && ratioFila <= 0.75)
                return "Zona media de buena altura visual";
            if (ratioFila > 0.75 && centrado)
                return "Zona superior centrada (vista panorámica)";
            if (ratioFila > 0.75)
                return "Zona superior disponible";
            return centrado ? "Zona delantera centrada" : "Mejor ubicación disponible en sala";
        }

        private static List<AsientoMapaDTO> GenerarMapaEstandarFallback()
        {
            var lista = new List<AsientoMapaDTO>();
            int id = 1;
            foreach (var fila in new[] { "A", "B", "C", "D", "E", "F", "G", "H" })
            {
                for (int num = 1; num <= 20; num++)
                {
                    lista.Add(new AsientoMapaDTO { IdAsiento = id++, Fila = fila, Numero = num, Ocupado = false });
                }
            }
            return lista;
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
                RespuestaTexto = $"¡{saludoNombre}! Soy CineramaBot, tu asistente inteligente de Cinerama.{extra} ¿En qué te ayudo hoy?",
                SugerenciasRapidas = perfil != null
                    ? new List<string>
                    {
                        "Recomiéndame una película",
                        "Recomiéndame el mejor asiento",
                        "Horarios disponibles hoy",
                        "Mis puntos"
                    }
                    : new List<string>
                    {
                        "Recomiéndame una película",
                        "Recomiéndame el mejor asiento",
                        "Plan en familia",
                        "Horarios disponibles hoy"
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
                && p.AsientosLibresProximaFuncion.Value <= UmbralPocasButacas)
            {
                string etiquetaButacas = p.AsientosLibresProximaFuncion.Value == 1
                    ? "⚠️ ¡Queda solo 1 última butaca!"
                    : $"⚠️ ¡Quedan pocas butacas ({p.AsientosLibresProximaFuncion.Value} libres)!";
                return $"{baseDesc} · {etiquetaButacas}";
            }

            return baseDesc;
        }

        private static string LimpiarContextoDeMensaje(string? mensaje)
        {
            if (string.IsNullOrWhiteSpace(mensaje)) return string.Empty;
            return Regex.Replace(mensaje, @"\[Contexto interno de sesi[oó]n:.*?\]", "", RegexOptions.IgnoreCase | RegexOptions.Singleline).Trim();
        }

        private static bool EsSolicitudMejorAsiento(string? textoSinContexto)
        {
            var t = Normalizar(textoSinContexto);
            if (string.IsNullOrWhiteSpace(t)) return false;

            // No interceptar dudas frecuentes de soporte ni descarga de boletos PDF
            if (ContieneAlguno(t, "cuantas entradas", "maximo", "aceptan yape", "aceptan plin", "como compro", "descargar", "ultimo boleto", "pdf", "qr"))
                return false;

            if (ContieneAlguno(
                t,
                "mejor asiento", "mejores asientos",
                "mejor butaca", "mejores butacas",
                "mejor ubicacion", "mejores ubicaciones",
                "recomiendame asiento", "recomiendame un asiento", "recomiendame el asiento", "recomiendame el mejor asiento", "recomiendame los mejores asientos",
                "recomiendame asientos", "recomiendame butaca", "recomiendame una butaca", "recomiendame butacas", "recomiendame las mejores butacas",
                "sugiereme asiento", "sugiereme un asiento", "sugiereme asientos", "sugiereme butaca", "sugiereme butacas",
                "que asiento me recomiendas", "que asientos me recomiendas", "que butaca me recomiendas", "que butacas me recomiendas",
                "reservame", "reservar entrada", "reservar entradas", "reservar boleto", "reservar boletos", "reservar asiento", "reservar asientos", "reservar butaca", "reservar butacas",
                "asientos juntos", "butacas juntas", "preselecciona", "pre-selecciona"))
            {
                return true;
            }

            if (Regex.IsMatch(t, @"\b([1-6]|un|una|dos|tres|cuatro|cinco|seis)\s+(mejores\s+)?(asientos?|butacas?|entradas?|boletos?|personas?)\b")
                && !ContieneAlguno(t, "punto", "canje", "gratis", "tengo"))
            {
                return true;
            }

            return false;
        }

        private static int ExtraerCantidadAsientos(string? textoSinContexto)
        {
            var t = Normalizar(textoSinContexto);
            if (string.IsNullOrWhiteSpace(t)) return 2;

            var matchNum = Regex.Match(t, @"\b([1-6])\s*(?:mejores\s+)?(?:asientos?|butacas?|entradas?|boletos?|personas?|tickets?)\b");
            if (!matchNum.Success)
                matchNum = Regex.Match(t, @"\bpara\s+([1-6])\s*(?:personas?|amigos?)?\b");

            if (matchNum.Success && int.TryParse(matchNum.Groups[1].Value, out int n))
                return Math.Clamp(n, 1, 6);

            var palabrasNumero = new Dictionary<string, int>
            {
                ["un"] = 1, ["una"] = 1, ["uno"] = 1,
                ["dos"] = 2, ["pareja"] = 2,
                ["tres"] = 3, ["cuatro"] = 4, ["cinco"] = 5, ["seis"] = 6
            };

            foreach (var kv in palabrasNumero)
            {
                if (Regex.IsMatch(t, $@"\b{kv.Key}\s+(?:mejores\s+)?(?:asientos?|butacas?|entradas?|boletos?|personas?)\b"))
                    return kv.Value;
            }

            if (ContieneAlguno(t, "en pareja", "para dos"))
                return 2;

            if (ContieneAlguno(t, "mejores asientos", "mejores butacas", "asientos juntos", "butacas juntas", "entradas", "boletos"))
                return 2;

            if (ContieneAlguno(t, "mejor asiento", "mejor butaca", "que asiento", "que butaca", "solo yo", "para mi"))
                return 1;

            return 2;
        }

        private static string? LimpiarTituloPelicula(string? titulo)
        {
            if (string.IsNullOrWhiteSpace(titulo)) return null;
            var norm = Normalizar(titulo);
            if (ContieneAlguno(norm, "cualquiera", "todos", "todas", "hoy", "recomendad", "favorit", "ningun"))
                return null;
            return titulo.Trim();
        }

        private static string? ExtraerTituloPeliculaConocido(string? textoSinContexto)
        {
            var t = Normalizar(textoSinContexto);
            if (string.IsNullOrWhiteSpace(t)) return null;

            var conocidas = new (string Clave, string Filtro)[]
            {
                ("spider-man", "Spider-Man"),
                ("spiderman", "Spider-Man"),
                ("hombre arana", "Spider-Man"),
                ("toy story", "Toy Story"),
                ("minions", "Minions"),
                ("moana", "Moana"),
                ("demon slayer", "Demon Slayer"),
                ("kimetsu", "Demon Slayer"),
                ("dune", "Dune"),
                ("noche sin paz", "Noche Sin Paz"),
                ("caja del demonio", "Caja del Demonio"),
                ("juegos del hambre", "Juegos del Hambre")
            };

            foreach (var item in conocidas)
            {
                if (t.Contains(item.Clave))
                    return item.Filtro;
            }

            return null;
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

        private sealed record UbicacionFiltro(int? IdCineFiltro, string? CiudadFiltro, string? EtiquetaTexto, bool EsExplicita);

        private async Task<UbicacionFiltro> ResolverUbicacionAsync(WatsonWebhookRequestDTO request, string mensajeSinContexto)
        {
            var cines = (await _cineRepository.ListarCinesAsync(null)).ToList();
            var t = Normalizar(mensajeSinContexto);

            if (cines.Any() && !string.IsNullOrWhiteSpace(t))
            {
                // 1. Buscar coincidencia explícita por nombre de sede (ej. "Pacífico", "Minka", "Sol", "Megaplaza")
                foreach (var cine in cines)
                {
                    var nombreNorm = Normalizar(cine.Nombre);
                    var nombreCorto = nombreNorm.Replace("cinerama", "").Trim();

                    if (!string.IsNullOrWhiteSpace(nombreCorto)
                        && Regex.IsMatch(t, $@"\b{Regex.Escape(nombreCorto)}\b"))
                    {
                        string etiqueta = !string.IsNullOrWhiteSpace(cine.Ciudad)
                            ? $"{cine.Ciudad} ({cine.Nombre})"
                            : cine.Nombre;
                        return new UbicacionFiltro(cine.IdCine, cine.Ciudad, etiqueta, true);
                    }
                }

                // 2. Buscar coincidencia explícita por ciudad (ej. "estoy en Lima", "en Piura", "Cusco")
                var ciudades = cines
                    .Where(c => !string.IsNullOrWhiteSpace(c.Ciudad))
                    .GroupBy(c => c.Ciudad, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var grupo in ciudades)
                {
                    var ciudadNorm = Normalizar(grupo.Key);
                    if (Regex.IsMatch(t, $@"\b{Regex.Escape(ciudadNorm)}\b"))
                    {
                        var sedePrincipal = grupo.First();
                        string etiqueta = grupo.Count() == 1
                            ? $"{grupo.Key} ({sedePrincipal.Nombre})"
                            : grupo.Key;
                        return new UbicacionFiltro(sedePrincipal.IdCine, grupo.Key, etiqueta, true);
                    }
                }
            }

            // 3. Si no mencionó ciudad/sede en el mensaje, revisar si vino CineId o Ciudad desde el filtro de la web / Watson
            if (request.CineId.HasValue && request.CineId.Value > 0)
            {
                var cine = cines.FirstOrDefault(c => c.IdCine == request.CineId.Value);
                string? etiqueta = cine != null
                    ? (!string.IsNullOrWhiteSpace(cine.Ciudad) ? $"{cine.Ciudad} ({cine.Nombre})" : cine.Nombre)
                    : null;
                return new UbicacionFiltro(request.CineId.Value, cine?.Ciudad ?? request.Ciudad, etiqueta, true);
            }

            if (!string.IsNullOrWhiteSpace(request.Ciudad))
            {
                var ciudadReqNorm = Normalizar(request.Ciudad);
                var sedeCiudad = cines.FirstOrDefault(c => Normalizar(c.Ciudad) == ciudadReqNorm);
                if (sedeCiudad != null)
                {
                    return new UbicacionFiltro(sedeCiudad.IdCine, sedeCiudad.Ciudad, $"{sedeCiudad.Ciudad} ({sedeCiudad.Nombre})", true);
                }
                return new UbicacionFiltro(null, request.Ciudad.Trim(), request.Ciudad.Trim(), true);
            }

            return new UbicacionFiltro(null, null, null, false);
        }

        private static (string Etiqueta, int HoraMin, int HoraMax)? ExtraerFranjaHoraria(string? textoSinContexto)
        {
            var t = Normalizar(textoSinContexto);
            if (string.IsNullOrWhiteSpace(t)) return null;

            if (ContieneAlguno(t, "en la noche", "por la noche", "de noche", "hoy noche", "noche"))
                return ("en la noche", 19, 23);

            if (ContieneAlguno(t, "en la tarde", "por la tarde", "de tarde", "hoy tarde", "media tarde"))
                return ("en la tarde", 13, 18);

            if (ContieneAlguno(t, "en la manana", "por la manana", "de manana", "a la manana", "manana temprano", "matinal"))
                return ("en la mañana", 6, 12);

            return null;
        }

        private static string ConstruirUrlDetallePelicula(int idPelicula, int? idCine, string? ciudad)
        {
            if (idCine.HasValue && idCine.Value > 0)
            {
                return !string.IsNullOrWhiteSpace(ciudad)
                    ? $"/Cartelera/Detalle/{idPelicula}?idCine={idCine.Value}&ciudad={Uri.EscapeDataString(ciudad)}"
                    : $"/Cartelera/Detalle/{idPelicula}?idCine={idCine.Value}";
            }

            return $"/Cartelera/Detalle/{idPelicula}";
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
