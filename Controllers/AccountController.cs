using System.Security.Claims;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CineramaWebApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly IAuthService _authService;
        private readonly ILogger<AccountController> _logger;

        public AccountController(IAuthService authService, ILogger<AccountController> logger)
        {
            _authService = authService;
            _logger = logger;
        }

        // GET: /Account/Login -> redirige a la pantalla de identificación
        [HttpGet]
        public IActionResult Login()
        {
            return RedirectToAction("Identificacion", "Venta");
        }

        // POST: /Account/Login
        [HttpPost]
        public async Task<IActionResult> Login([FromBody] LoginDTO dto)
        {
            if (dto == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
                return Json(new { exito = false, mensaje = "Por favor, ingresa tu correo y contraseña para continuar." });

            try
            {
                var usuario = await _authService.LoginAsync(dto);

                if (usuario == null)
                    return Json(new { exito = false, mensaje = "El correo o la contraseña no coinciden. Verifica tus datos e inténtalo de nuevo." });

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, usuario.IdUsuario.ToString()),
                    new Claim(ClaimTypes.Name, $"{usuario.Nombre} {usuario.Apellido}"),
                    new Claim(ClaimTypes.Email, usuario.Email),
                    new Claim(ClaimTypes.Role, usuario.TipoUsuario),
                    new Claim("Puntos", usuario.PuntosAcumulados.ToString())
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity));

                return Json(new { exito = true, mensaje = "¡Bienvenido a Cinerama!", usuario });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al iniciar sesión para {Email}", dto.Email);
                return Json(new { exito = false, mensaje = "Tuvimos un problema técnico inesperado. Por favor, inténtalo nuevamente en unos momentos." });
            }
        }

        // POST: /Account/Registrar
        [HttpPost]
        public async Task<IActionResult> Registrar([FromBody] RegistroDTO dto)
        {
            if (dto == null || !ModelState.IsValid || string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
                return Json(new { exito = false, mensaje = "Por favor, completa todos los campos obligatorios para crear tu cuenta." });

            try
            {
                int idNuevo = await _authService.RegistrarClienteAsync(
                    dto.Nombre,
                    dto.Apellido,
                    dto.Email,
                    dto.Password,
                    dto.Telefono,
                    dto.FechaNacimiento);

                return Json(new { exito = true, mensaje = "¡Tu cuenta fue creada con éxito!", idUsuario = idNuevo });
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                return Json(new { exito = false, mensaje = "Este correo ya tiene una cuenta en Cinerama. ¿Deseas iniciar sesión?" });
            }
            catch (SqlException ex) when (ex.Number >= 50000 && ex.Number <= 50099)
            {
                return Json(new { exito = false, mensaje = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error inesperado al registrar usuario {Email}", dto.Email);
                return Json(new { exito = false, mensaje = "No pudimos completar tu registro en este momento. Inténtalo nuevamente en unos segundos." });
            }
        }

        // POST: /Account/Logout
        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Json(new { exito = true });
        }
    }

    public class RegistroDTO
    {
        public string Nombre { get; set; } = string.Empty;
        public string Apellido { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public DateTime FechaNacimiento { get; set; }
    }
}
