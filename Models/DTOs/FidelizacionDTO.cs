namespace CineramaWebApp.Models.DTOs
{
    public class BeneficioFidelizacionDTO
    {
        public int IdBeneficio { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public int PuntosRequeridos { get; set; }
        public string TipoBeneficio { get; set; } = string.Empty;
        public decimal ValorDescuento { get; set; }
        public bool EstadoActivo { get; set; }
    }

    public class MovimientoPuntosDTO
    {
        public int IdTransaccion { get; set; }
        public int? IdVenta { get; set; }
        public string TipoMovimiento { get; set; } = string.Empty;
        public int Puntos { get; set; }
        public int SaldoResultante { get; set; }
        public string? Descripcion { get; set; }
        public DateTime FechaHora { get; set; }
    }

    public class DetalleBoletoDTO
    {
        public int IdVenta { get; set; }
        public string CodigoTicket { get; set; } = string.Empty;
        public string UrlPDF { get; set; } = string.Empty;
        public string Cliente { get; set; } = string.Empty;
        public string EmailCliente { get; set; } = string.Empty;
        public string Pelicula { get; set; } = string.Empty;
        public string Cine { get; set; } = string.Empty;
        public string Sala { get; set; } = string.Empty;
        public DateTime FechaHora { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal MontoFinal { get; set; }
        public decimal MontoDescuento { get; set; }
        public int PuntosCanjeados { get; set; }
        public string MetodoPago { get; set; } = "TARJETA";
        public string AsientosTexto { get; set; } = string.Empty;
    }

    public class SimulacionCanjeDTO
    {
        public bool EsValido { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public int PuntosAplicados { get; set; }
        public decimal MontoDescuento { get; set; }
        public decimal TotalFinal { get; set; }
    }
}
