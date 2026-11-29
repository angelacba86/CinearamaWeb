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
    }
}
