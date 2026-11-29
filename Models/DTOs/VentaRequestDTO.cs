namespace CineramaWebApp.Models.DTOs
{
    public class VentaRequestDTO
    {
        public int IdFuncion { get; set; }
        public int IdUsuario { get; set; }
        public List<int> ListaAsientos { get; set; } = new List<int>();

        // HU06: Método de pago simulado y datos opcionales de tarjeta / correo invitado
        public string MetodoPago { get; set; } = "TARJETA"; // TARJETA | YAPE_PLIN | PUNTOS
        public string? NumeroTarjeta { get; set; }
        public string? FechaVencimiento { get; set; }
        public string? Cvv { get; set; }
        public string? TitularTarjeta { get; set; }
        public string? CorreoInvitado { get; set; }

        // HU10: Canje de puntos de fidelización
        public int PuntosACanjear { get; set; } = 0;
        public string TipoCanje { get; set; } = "NINGUNO"; // NINGUNO | ENTRADA_GRATIS | DESCUENTO_MONTO
    }

    public class VentaResponseDTO
    {
        public bool Exito { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public int IdVenta { get; set; }
        public string CodigoTicket { get; set; } = string.Empty;
        public string UrlPDF { get; set; } = string.Empty;
        public string IdTransaccion { get; set; } = string.Empty;
        public decimal MontoBruto { get; set; }
        public decimal MontoDescuento { get; set; }
        public decimal MontoFinal { get; set; }
        public int PuntosCanjeados { get; set; }
        public int PuntosGanados { get; set; }
        public int SaldoPuntosActual { get; set; }
        public string MetodoPago { get; set; } = "TARJETA";
        public bool CorreoEnviado { get; set; }
    }
}
