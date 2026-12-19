namespace CineramaWebApp.Models.DTOs
{
    public class PerfilCinefiloDTO
    {
        public int IdUsuario { get; set; }
        public string PrimerNombre { get; set; } = string.Empty;
        public int PuntosFidelizacion { get; set; }
        public string? FormatoPreferido { get; set; }
        public int? SedeHabitual { get; set; }
        public string? GenerosPreferidos { get; set; }
        public string? GenerosDescubiertos { get; set; }
        public string? GenerosComprados { get; set; }
    }

    public class PeliculaRecomendadaDTO
    {
        public int IdPelicula { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string Genero { get; set; } = string.Empty;
        public int DuracionMinutos { get; set; }
        public string Clasificacion { get; set; } = string.Empty;
        public string? Sinopsis { get; set; }
        public string? PosterUrl { get; set; }
        public int PuntajeAfinidad { get; set; }
        public DateTime ProximoHorario { get; set; }
        public decimal PrecioMinimo { get; set; }
        public int? IdProximaFuncion { get; set; }
        public string? NombreCine { get; set; }
        public int? AsientosLibresProximaFuncion { get; set; }
        public int TotalEntradasVendidas { get; set; }
    }

    public class HorarioDisponibleDTO
    {
        public int IdFuncion { get; set; }
        public int IdPelicula { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string Cine { get; set; } = string.Empty;
        public string Ciudad { get; set; } = string.Empty;
        public int NumeroSala { get; set; }
        public DateTime Horario { get; set; }
        public decimal PrecioUnitario { get; set; }
        public int AsientosLibres { get; set; }
    }

    public class UltimoBoletoDTO
    {
        public int IdVenta { get; set; }
        public string CodigoTicket { get; set; } = string.Empty;
        public string UrlPDF { get; set; } = string.Empty;
        public string Pelicula { get; set; } = string.Empty;
        public string Cine { get; set; } = string.Empty;
        public string Sala { get; set; } = string.Empty;
        public DateTime Horario { get; set; }
        public decimal MontoFinal { get; set; }
        public DateTime FechaCompra { get; set; }
    }

    public class WatsonWebhookRequestDTO
    {
        public string? Action { get; set; }
        public string? Intent { get; set; }
        public string? Mensaje { get; set; }
        public int? UserId { get; set; }
        public string? Email { get; set; }
        public int? CineId { get; set; }
        public string? Ciudad { get; set; }
        public string? Genero { get; set; }
        public string? TituloPelicula { get; set; }
        public string? Plan { get; set; } // ninos | pareja | corta | terror
    }

    public class WatsonTarjetaDTO
    {
        public string Titulo { get; set; } = string.Empty;
        public string Subtitulo { get; set; } = string.Empty;
        public string? Descripcion { get; set; }
        public string? ImagenUrl { get; set; }
        public string TextoBoton { get; set; } = "Ver Funciones";
        public string UrlAccion { get; set; } = "/Cartelera/Index";
    }

    public class WatsonWebhookResponseDTO
    {
        public bool Exito { get; set; } = true;
        public string IntentDetectado { get; set; } = "saludo";
        public string RespuestaTexto { get; set; } = string.Empty;
        public List<WatsonTarjetaDTO> Tarjetas { get; set; } = new();
        public List<string> SugerenciasRapidas { get; set; } = new();
    }
}
