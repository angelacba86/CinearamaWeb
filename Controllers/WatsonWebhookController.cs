using System.Security.Claims;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Services;
using Microsoft.AspNetCore.Mvc;

namespace CineramaWebApp.Controllers
{
    [ApiController]
    [Route("api/watson")]
    public class WatsonWebhookController : ControllerBase
    {
        private readonly IRecomendacionService _recomendacionService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WatsonWebhookController> _logger;

        public WatsonWebhookController(
            IRecomendacionService recomendacionService,
            IConfiguration configuration,
            ILogger<WatsonWebhookController> logger)
        {
            _recomendacionService = recomendacionService;
            _configuration = configuration;
            _logger = logger;
        }

        // POST: /api/watson/webhook (Endpoint oficial para IBM Watson Assistant Cloud)
        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook([FromBody] WatsonWebhookRequestDTO? request)
        {
            var expectedSecret = _configuration["WatsonSettings:WebhookSecret"];
            if (!string.IsNullOrWhiteSpace(expectedSecret))
            {
                var headerSecret = Request.Headers["X-Watson-Secret"].FirstOrDefault();
                if (!string.Equals(headerSecret, expectedSecret, StringComparison.Ordinal))
                {
                    return Unauthorized(new { exito = false, mensaje = "Acceso no autorizado al webhook de Watson." });
                }
            }

            if (request == null)
            {
                return BadRequest(new { exito = false, mensaje = "La solicitud al asistente está vacía." });
            }

            try
            {
                var respuesta = await _recomendacionService.ProcesarConsultaAsync(request);

                // Convertir rutas relativas a URLs absolutas reales para agentes externos (IBM watsonx Orchestrate)
                var scheme = Request.Host.Host.EndsWith("azurewebsites.net", StringComparison.OrdinalIgnoreCase)
                    ? "https"
                    : (Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? Request.Scheme);
                var baseUrl = $"{scheme}://{Request.Host}";
                foreach (var tarjeta in respuesta.Tarjetas)
                {
                    if (!string.IsNullOrWhiteSpace(tarjeta.UrlAccion) && tarjeta.UrlAccion.StartsWith("/"))
                    {
                        tarjeta.UrlAccion = baseUrl + tarjeta.UrlAccion;
                    }
                    if (!string.IsNullOrWhiteSpace(tarjeta.ImagenUrl) && tarjeta.ImagenUrl.StartsWith("/"))
                    {
                        tarjeta.ImagenUrl = baseUrl + tarjeta.ImagenUrl;
                    }
                    if (!string.IsNullOrWhiteSpace(tarjeta.ImagenUrl))
                    {
                        tarjeta.ImagenUrl = OptimizarPosterCloudinary(tarjeta.ImagenUrl);
                    }

                    // Para boletos PDF, mantener el enlace directo también en Descripcion
                    if (!string.IsNullOrWhiteSpace(tarjeta.UrlAccion)
                        && tarjeta.UrlAccion.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        tarjeta.Descripcion = string.IsNullOrWhiteSpace(tarjeta.Descripcion)
                            ? $"Descargar PDF: {tarjeta.UrlAccion}"
                            : $"{tarjeta.Descripcion} · Descargar PDF: {tarjeta.UrlAccion}";
                    }
                }

                // Maquetar tarjetas en bloques verticales Markdown (sin tablas) para visualización amigable en chat angosto
                if (respuesta.Tarjetas.Count > 0)
                {
                    respuesta.RespuestaTexto = FormatearBloquesVerticalesMarkdown(respuesta);
                }

                return Ok(respuesta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en /api/watson/webhook");
                return StatusCode(500, new WatsonWebhookResponseDTO
                {
                    Exito = false,
                    RespuestaTexto = "En este momento no pude consultar la cartelera. Inténtalo nuevamente en unos segundos."
                });
            }
        }

        // POST: /api/watson/chat (Endpoint del widget web local, usa la sesión real del usuario)
        [HttpPost("chat")]
        public async Task<IActionResult> ChatLocal([FromBody] WatsonWebhookRequestDTO? request)
        {
            request ??= new WatsonWebhookRequestDTO();

            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(idClaim, out int idUsuarioSesion))
                {
                    request.UserId = idUsuarioSesion;
                }
            }

            try
            {
                var respuesta = await _recomendacionService.ProcesarConsultaAsync(request);

                // Convertir rutas relativas a URLs absolutas
                var scheme = Request.Host.Host.EndsWith("azurewebsites.net", StringComparison.OrdinalIgnoreCase)
                    ? "https"
                    : (Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? Request.Scheme);
                var baseUrl = $"{scheme}://{Request.Host}";
                foreach (var tarjeta in respuesta.Tarjetas)
                {
                    if (!string.IsNullOrWhiteSpace(tarjeta.UrlAccion) && tarjeta.UrlAccion.StartsWith("/"))
                    {
                        tarjeta.UrlAccion = baseUrl + tarjeta.UrlAccion;
                    }
                    if (!string.IsNullOrWhiteSpace(tarjeta.ImagenUrl) && tarjeta.ImagenUrl.StartsWith("/"))
                    {
                        tarjeta.ImagenUrl = baseUrl + tarjeta.ImagenUrl;
                    }
                }

                return Ok(respuesta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en /api/watson/chat");
                return Ok(new WatsonWebhookResponseDTO
                {
                    Exito = false,
                    RespuestaTexto = "Tuve un pequeño inconveniente para responderte. Inténtalo nuevamente."
                });
            }
        }

        private static string OptimizarPosterCloudinary(string url)
        {
            const string marcador = "/image/upload/";
            if (url.Contains("res.cloudinary.com", StringComparison.OrdinalIgnoreCase)
                && url.Contains(marcador, StringComparison.OrdinalIgnoreCase)
                && !url.Contains("/image/upload/w_", StringComparison.OrdinalIgnoreCase))
            {
                int idx = url.IndexOf(marcador, StringComparison.OrdinalIgnoreCase) + marcador.Length;
                return url.Insert(idx, "w_200,c_limit,q_auto,f_auto/");
            }
            return url;
        }

        private static string FormatearBloquesVerticalesMarkdown(WatsonWebhookResponseDTO respuesta)
        {
            var bloques = new List<string>();
            var intent = (respuesta.IntentDetectado ?? string.Empty).ToLowerInvariant();

            foreach (var t in respuesta.Tarjetas)
            {
                var lineas = new List<string>();

                if (intent is "recomendar_pelicula" or "buscar_por_genero" or "recomendar_por_plan")
                {
                    if (!string.IsNullOrWhiteSpace(t.ImagenUrl))
                        lineas.Add($"![{t.Titulo}]({t.ImagenUrl})");

                    lineas.Add($"**{t.Titulo}**");

                    if (!string.IsNullOrWhiteSpace(t.Subtitulo))
                        lineas.Add(t.Subtitulo);

                    if (!string.IsNullOrWhiteSpace(t.Descripcion))
                        lineas.Add($"🕒 {t.Descripcion}");

                    if (!string.IsNullOrWhiteSpace(t.UrlAccion))
                        lineas.Add($"👉 [{t.TextoBoton}]({t.UrlAccion})");
                }
                else if (intent == "mi_ultimo_boleto")
                {
                    lineas.Add($"🎟️ **{t.Titulo}**");

                    if (!string.IsNullOrWhiteSpace(t.Subtitulo))
                        lineas.Add($"📍 {t.Subtitulo}");

                    if (!string.IsNullOrWhiteSpace(t.Descripcion))
                    {
                        var descLimpia = t.Descripcion.Split(" · Descargar PDF:")[0].Trim();
                        lineas.Add($"💳 {descLimpia}");
                    }

                    if (!string.IsNullOrWhiteSpace(t.UrlAccion))
                        lineas.Add($"📄 [{t.TextoBoton}]({t.UrlAccion})");
                }
                else if (intent is "horarios_hoy" or "recomendar_asiento" or "mejor_asiento" or "reserva_rapida")
                {
                    if (!string.IsNullOrWhiteSpace(t.ImagenUrl))
                        lineas.Add($"![{t.Titulo}]({t.ImagenUrl})");

                    lineas.Add($"🎬 **{t.Titulo}**");

                    if (!string.IsNullOrWhiteSpace(t.Subtitulo))
                        lineas.Add($"📍 {t.Subtitulo}");

                    if (!string.IsNullOrWhiteSpace(t.Descripcion))
                        lineas.Add($"💺 {t.Descripcion}");

                    if (!string.IsNullOrWhiteSpace(t.UrlAccion))
                        lineas.Add($"👉 [{t.TextoBoton}]({t.UrlAccion})");
                }
                else if (intent == "consultar_sedes")
                {
                    var tituloSede = !string.IsNullOrWhiteSpace(t.Subtitulo)
                        ? $"📍 **{t.Titulo}** *({t.Subtitulo})*"
                        : $"📍 **{t.Titulo}**";
                    lineas.Add(tituloSede);

                    if (!string.IsNullOrWhiteSpace(t.Descripcion))
                        lineas.Add(t.Descripcion);

                    if (!string.IsNullOrWhiteSpace(t.UrlAccion))
                        lineas.Add($"👉 [{t.TextoBoton}]({t.UrlAccion})");
                }
                else
                {
                    lineas.Add($"⭐ **{t.Titulo}**");
                    if (!string.IsNullOrWhiteSpace(t.Subtitulo))
                        lineas.Add(t.Subtitulo);
                    if (!string.IsNullOrWhiteSpace(t.Descripcion))
                        lineas.Add(t.Descripcion);
                    if (!string.IsNullOrWhiteSpace(t.UrlAccion))
                        lineas.Add($"👉 [{t.TextoBoton}]({t.UrlAccion})");
                }

                bloques.Add(string.Join("  \n", lineas));
            }

            return $"{respuesta.RespuestaTexto}\n\n{string.Join("\n\n---\n\n", bloques)}";
        }
    }
}
