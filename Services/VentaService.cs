using System.Text.RegularExpressions;
using CineramaWebApp.Models.DTOs;
using CineramaWebApp.Repositories;

namespace CineramaWebApp.Services
{
    public class VentaService : IVentaService
    {
        private readonly IVentaRepository _ventaRepository;

        public VentaService(IVentaRepository ventaRepository)
        {
            _ventaRepository = ventaRepository;
        }

        public async Task<VentaResponseDTO> ProcesarVentaAsync(VentaRequestDTO ventaDto)
        {
            if (ventaDto.ListaAsientos == null || !ventaDto.ListaAsientos.Any())
            {
                return new VentaResponseDTO
                {
                    Exito = false,
                    Mensaje = "Elige al menos una butaca en el mapa para continuar con tu compra."
                };
            }

            if (ventaDto.ListaAsientos.Count > 6)
            {
                return new VentaResponseDTO
                {
                    Exito = false,
                    Mensaje = "Puedes elegir hasta 6 butacas por compra. Ajusta tu selección para continuar."
                };
            }

            // HU06: Validación de tarjeta con algoritmo de Luhn cuando el método es TARJETA
            var metodo = (ventaDto.MetodoPago ?? "TARJETA").Trim().ToUpperInvariant();
            ventaDto.MetodoPago = metodo;

            if (metodo == "TARJETA")
            {
                var errorTarjeta = ValidarDatosTarjeta(ventaDto.NumeroTarjeta, ventaDto.FechaVencimiento, ventaDto.Cvv, ventaDto.TitularTarjeta);
                if (errorTarjeta != null)
                {
                    return new VentaResponseDTO
                    {
                        Exito = false,
                        Mensaje = errorTarjeta
                    };
                }
            }

            return await _ventaRepository.FinalizarCompraAsync(ventaDto);
        }

        public static string? ValidarDatosTarjeta(string? numero, string? vencimiento, string? cvv, string? titular)
        {
            var digitos = Regex.Replace(numero ?? "", @"\D", "");
            if (digitos.Length < 13 || digitos.Length > 19 || !ValidarLuhn(digitos))
            {
                return "El número de tarjeta no parece válido. Revisa los dígitos e inténtalo nuevamente.";
            }

            if (string.IsNullOrWhiteSpace(vencimiento) || !Regex.IsMatch(vencimiento.Trim(), @"^(0[1-9]|1[0-2])\/\d{2}$"))
            {
                return "Ingresa la fecha de vencimiento con formato mes/año (por ejemplo, 12/28).";
            }

            var partes = vencimiento.Trim().Split('/');
            int mes = int.Parse(partes[0]);
            int anio = 2000 + int.Parse(partes[1]);
            var ultimoDiaMes = new DateTime(anio, mes, DateTime.DaysInMonth(anio, mes));
            if (ultimoDiaMes < DateTime.Today)
            {
                return "Tu tarjeta está vencida. Prueba con otra tarjeta o paga con Yape/Plin.";
            }

            var cvvLimpio = (cvv ?? "").Trim();
            if (!Regex.IsMatch(cvvLimpio, @"^\d{3,4}$"))
            {
                return "El código de seguridad (CVV) debe tener 3 o 4 dígitos.";
            }

            if (string.IsNullOrWhiteSpace(titular) || titular.Trim().Length < 3)
            {
                return "Ingresa el nombre del titular tal como figura en la tarjeta.";
            }

            return null;
        }

        public static bool ValidarLuhn(string numeroDigitos)
        {
            int suma = 0;
            bool duplicar = false;

            for (int i = numeroDigitos.Length - 1; i >= 0; i--)
            {
                int digito = numeroDigitos[i] - '0';
                if (duplicar)
                {
                    digito *= 2;
                    if (digito > 9) digito -= 9;
                }
                suma += digito;
                duplicar = !duplicar;
            }

            return suma > 0 && suma % 10 == 0;
        }
    }
}
