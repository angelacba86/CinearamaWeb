using System.Security.Claims;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;
using CineramaWebApp.Services;
using Microsoft.AspNetCore.Mvc;

namespace CineramaWebApp.Controllers
{
    public class VentaController : Controller
    {
        private readonly IVentaService _ventaService;
        private readonly IBoletoService _boletoService;
        private readonly IEmailService _emailService;
        private readonly IFidelizacionService _fidelizacionService;
        private readonly ICarteleraRepository _carteleraRepository;
        private readonly IVentaRepository _ventaRepository;

        public VentaController(
            IVentaService ventaService,
            IBoletoService boletoService,
            IEmailService emailService,
            IFidelizacionService fidelizacionService,
            ICarteleraRepository carteleraRepository,
            IVentaRepository ventaRepository)
        {
            _ventaService = ventaService;
            _boletoService = boletoService;
            _emailService = emailService;
            _fidelizacionService = fidelizacionService;
            _carteleraRepository = carteleraRepository;
            _ventaRepository = ventaRepository;
        }

        // GET: /Venta/SeleccionarAsientos?idFuncion=1
        [HttpGet]
        [Route("Venta/SeleccionarAsiento")]
        [Route("Venta/SeleccionarAsientos")]
        public async Task<IActionResult> SeleccionarAsiento(int idFuncion = 1)
        {
            ViewBag.IdFuncion = idFuncion;
            ViewBag.PrecioUnitario = await _ventaRepository.ObtenerPrecioFuncionAsync(idFuncion);
            return View("SeleccionarAsientos");
        }

        // GET: /Venta/MapaAsientos?idFuncion=1
        [HttpGet]
        public async Task<IActionResult> MapaAsientos(int idFuncion)
        {
            var asientos = await _carteleraRepository.ObtenerMapaAsientosAsync(idFuncion);
            return Json(asientos);
        }

        // GET: /Venta/DatosFidelizacion (HU10: saldo real y catálogo de beneficios)
        [HttpGet]
        public async Task<IActionResult> DatosFidelizacion()
        {
            bool esRegistrado = User.Identity != null && User.Identity.IsAuthenticated;
            int saldoPuntos = 0;

            if (esRegistrado)
            {
                var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(idClaim, out int idUsuario))
                {
                    saldoPuntos = await _fidelizacionService.ObtenerPuntosUsuarioAsync(idUsuario);
                }
            }

            var beneficios = await _fidelizacionService.ObtenerCatalogoBeneficiosAsync();

            return Json(new
            {
                esRegistrado,
                saldoPuntos,
                usuarioNombre = User.Identity?.Name ?? "Invitado",
                emailUsuario = User.FindFirst(ClaimTypes.Email)?.Value ?? "",
                beneficios
            });
        }

        // POST: /Venta/ProcesarCompra
        [HttpPost]
        public async Task<IActionResult> ProcesarCompra([FromBody] VentaRequestDTO dto)
        {
            if (dto == null || dto.ListaAsientos == null || !dto.ListaAsientos.Any())
            {
                return Json(new { exito = false, mensaje = "Elige al menos una butaca en el mapa para continuar con tu compra." });
            }

            bool usuarioAutenticado = User.Identity != null && User.Identity.IsAuthenticated;
            if (usuarioAutenticado)
            {
                var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (int.TryParse(idClaim, out int idUsuarioSesion))
                {
                    dto.IdUsuario = idUsuarioSesion;
                }
            }
            else
            {
                if (dto.IdUsuario <= 0)
                {
                    // Usuario invitado / anónimo predeterminado en BD
                    dto.IdUsuario = 1;
                }
                // Un invitado no puede canjear puntos
                dto.PuntosACanjear = 0;
                dto.TipoCanje = "NINGUNO";
            }

            // 1. Procesar la transacción en la Base de Datos (usp_FinalizarCompra con SERIALIZABLE + Canje atómico)
            var resultadoVenta = await _ventaService.ProcesarVentaAsync(dto);

            if (!resultadoVenta.Exito)
            {
                return Json(new { exito = false, mensaje = resultadoVenta.Mensaje });
            }

            // 2. Consultar datos reales de la venta para generar el Ticket PDF con QR real (HU07)
            try
            {
                var detalle = await _ventaRepository.ObtenerDetalleBoletoAsync(resultadoVenta.IdVenta);

                string clienteNombre = !string.IsNullOrWhiteSpace(detalle?.Cliente)
                    ? detalle.Cliente
                    : (User.Identity?.Name ?? "Cliente Invitado");
                string pelicula = detalle?.Pelicula ?? "Película Seleccionada";
                string cine = detalle?.Cine ?? "Cinerama";
                string sala = detalle?.Sala ?? "Sala 1";
                string fechaHora = detalle != null
                    ? detalle.FechaHora.ToString("dd/MM/yyyy HH:mm")
                    : DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                List<string> asientosLista = !string.IsNullOrWhiteSpace(detalle?.AsientosTexto)
                    ? detalle.AsientosTexto.Split(", ", StringSplitOptions.RemoveEmptyEntries).ToList()
                    : dto.ListaAsientos.Select(a => $"A-{a}").ToList();
                decimal montoFinal = detalle?.MontoFinal ?? resultadoVenta.MontoFinal;
                decimal montoDescuento = detalle?.MontoDescuento ?? resultadoVenta.MontoDescuento;
                int puntosCanjeados = detalle?.PuntosCanjeados ?? resultadoVenta.PuntosCanjeados;
                string metodoPago = detalle?.MetodoPago ?? resultadoVenta.MetodoPago;

                var (urlPdfGenerado, rutaFisicaPdf) = await _boletoService.GenerarTicketPdfAsync(
                    idVenta: resultadoVenta.IdVenta,
                    codigoTicket: resultadoVenta.CodigoTicket,
                    cliente: clienteNombre,
                    pelicula: pelicula,
                    cine: cine,
                    sala: sala,
                    fechaHora: fechaHora,
                    asientos: asientosLista,
                    montoTotal: montoFinal,
                    montoDescuento: montoDescuento,
                    puntosCanjeados: puntosCanjeados,
                    metodoPago: metodoPago
                );

                resultadoVenta.UrlPDF = urlPdfGenerado;
                await _ventaRepository.ActualizarUrlPdfBoletoAsync(resultadoVenta.IdVenta, urlPdfGenerado);

                // 3. Envío asíncrono de correo electrónico (HU07)
                string? correoDestino = usuarioAutenticado
                    ? (User.FindFirst(ClaimTypes.Email)?.Value ?? detalle?.EmailCliente)
                    : dto.CorreoInvitado;

                if (!string.IsNullOrWhiteSpace(correoDestino))
                {
                    resultadoVenta.CorreoEnviado = await _emailService.EnviarBoletoAsync(
                        correoDestino,
                        clienteNombre,
                        resultadoVenta.CodigoTicket,
                        pelicula,
                        rutaFisicaPdf,
                        cine: cine,
                        sala: sala,
                        fechaHora: fechaHora,
                        asientos: string.Join(", ", asientosLista),
                        montoFinal: montoFinal,
                        puntosGanados: resultadoVenta.PuntosGanados,
                        saldoPuntosActual: resultadoVenta.SaldoPuntosActual);
                }
            }
            catch (Exception ex)
            {
                // Si falla el PDF/correo, la venta en BD sigue siendo válida
                Console.WriteLine($"Advertencia al generar PDF o enviar correo: {ex.Message}");
            }

            return Json(new
            {
                exito = true,
                mensaje = "¡Compra realizada con éxito!",
                idVenta = resultadoVenta.IdVenta,
                idTransaccion = resultadoVenta.IdTransaccion,
                codigoTicket = resultadoVenta.CodigoTicket,
                urlPdf = resultadoVenta.UrlPDF,
                montoBruto = resultadoVenta.MontoBruto,
                montoDescuento = resultadoVenta.MontoDescuento,
                montoFinal = resultadoVenta.MontoFinal,
                puntosCanjeados = resultadoVenta.PuntosCanjeados,
                puntosGanados = resultadoVenta.PuntosGanados,
                saldoPuntosActual = resultadoVenta.SaldoPuntosActual,
                metodoPago = resultadoVenta.MetodoPago,
                correoEnviado = resultadoVenta.CorreoEnviado
            });
        }

        // GET: /Venta/Pago
        [HttpGet]
        public IActionResult Pago()
        {
            return View();
        }

        // GET: /Venta/Confirmacion
        [HttpGet]
        public IActionResult Confirmacion(
            int idVenta,
            string codigoTicket,
            string urlPdf,
            string? idTransaccion = null,
            decimal montoFinal = 0,
            decimal montoDescuento = 0,
            int puntosCanjeados = 0,
            int puntosGanados = 0,
            bool correoEnviado = false)
        {
            ViewBag.IdVenta = idVenta;
            ViewBag.CodigoTicket = codigoTicket;
            ViewBag.UrlPdf = urlPdf;
            ViewBag.IdTransaccion = idTransaccion ?? $"TXN-CIN-{idVenta}";
            ViewBag.MontoFinal = montoFinal;
            ViewBag.MontoDescuento = montoDescuento;
            ViewBag.PuntosCanjeados = puntosCanjeados;
            ViewBag.PuntosGanados = puntosGanados;
            ViewBag.CorreoEnviado = correoEnviado;
            return View();
        }

        // GET: /Venta/Identificacion
        [HttpGet]
        public IActionResult Identificacion()
        {
            return View();
        }
    }
}
