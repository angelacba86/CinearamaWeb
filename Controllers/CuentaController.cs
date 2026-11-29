using System.Security.Claims;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Models.ViewModels;
using CineramaWebApp.Repositories;
using CineramaWebApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CineramaWebApp.Controllers
{
    [Authorize]
    public class CuentaController : Controller
    {
        private readonly IFidelizacionService _fidelizacionService;
        private readonly IUsuarioRepository _usuarioRepository;
        private readonly ICineRepository _cineRepository;
        private readonly ILogger<CuentaController> _logger;

        public CuentaController(
            IFidelizacionService fidelizacionService,
            IUsuarioRepository usuarioRepository,
            ICineRepository cineRepository,
            ILogger<CuentaController> logger)
        {
            _fidelizacionService = fidelizacionService;
            _usuarioRepository = usuarioRepository;
            _cineRepository = cineRepository;
            _logger = logger;
        }

        // GET: /Cuenta/MiCuenta
        [HttpGet]
        public async Task<IActionResult> MiCuenta()
        {
            var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int idUsuario))
            {
                return RedirectToAction("Login", "Account");
            }

            var historialRaw = await _fidelizacionService.ObtenerHistorialComprasAsync(idUsuario);
            int puntosDB = await _fidelizacionService.ObtenerPuntosUsuarioAsync(idUsuario);
            var movimientos = await _fidelizacionService.ObtenerMovimientosPuntosAsync(idUsuario);
            var preferencias = await _usuarioRepository.ObtenerPreferenciasUsuarioAsync(idUsuario);

            var compras = new List<CompraHistorialViewModel>();
            foreach (dynamic item in historialRaw)
            {
                compras.Add(new CompraHistorialViewModel
                {
                    IdVenta = item.idVenta,
                    CodigoQR = item.codigoQR,
                    Fecha = item.fecha,
                    Monto = item.monto,
                    Pelicula = item.pelicula,
                    Cine = item.cine,
                    Funcion = item.funcion
                });
            }

            var modelo = new MiCuentaViewModel
            {
                Usuario = User.Identity?.Name ?? "Usuario",
                PuntosAcumulados = puntosDB.ToString(),
                Compras = compras,
                MovimientosPuntos = movimientos.ToList(),
                Preferencias = preferencias.ToList()
            };

            return View(modelo);
        }

        // GET: /Cuenta/CatalogoPreferencias (HU08: géneros, cines y preferencias actuales)
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> CatalogoPreferencias()
        {
            var generos = await _usuarioRepository.ListarGenerosAsync();
            var cines = await _cineRepository.ListarCinesAsync(null);
            IEnumerable<PreferenciaUsuarioDTO> actuales = Enumerable.Empty<PreferenciaUsuarioDTO>();

            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(idClaim, out int idUsuario))
                {
                    actuales = await _usuarioRepository.ObtenerPreferenciasUsuarioAsync(idUsuario);
                }
            }

            return Json(new
            {
                generos,
                cines,
                preferenciasActuales = actuales
            });
        }

        // POST: /Cuenta/GuardarPreferencias (HU08)
        [HttpPost]
        public async Task<IActionResult> GuardarPreferencias([FromBody] GuardarPreferenciasRequestDTO dto)
        {
            var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idClaim, out int idUsuario))
            {
                return Json(new { exito = false, mensaje = "Inicia sesión para guardar tus preferencias cinéfilas." });
            }

            if (dto == null || dto.GenerosIds == null || dto.GenerosIds.Count < 3)
            {
                return Json(new { exito = false, mensaje = "Elige al menos 3 géneros que te gusten para darte mejores recomendaciones." });
            }

            try
            {
                await _usuarioRepository.GuardarPreferenciasUsuarioAsync(
                    idUsuario,
                    dto.GenerosIds,
                    dto.FormatoPreferido,
                    dto.SedeHabitual);

                return Json(new { exito = true, mensaje = "¡Tus preferencias cinéfilas se guardaron con éxito!" });
            }
            catch (SqlException ex) when (ex.Number >= 50000 && ex.Number <= 50099)
            {
                return Json(new { exito = false, mensaje = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al guardar preferencias del usuario {IdUsuario}", idUsuario);
                return Json(new { exito = false, mensaje = "Tuvimos un problema técnico inesperado al guardar tus preferencias. Inténtalo nuevamente en unos momentos." });
            }
        }
    }
}
