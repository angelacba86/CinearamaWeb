namespace CineramaWebApp.Models.DTOs
{
    public class GeneroDTO
    {
        public int IdGenero { get; set; }
        public string NombreGenero { get; set; } = string.Empty;
    }

    public class PreferenciaUsuarioDTO
    {
        public int IdPreferencia { get; set; }
        public int IdUsuario { get; set; }
        public int IdGenero { get; set; }
        public string NombreGenero { get; set; } = string.Empty;
        public string FormatoPreferido { get; set; } = "2D - Subtitulada";
        public int? SedeHabitual { get; set; }
        public string? NombreSedeHabitual { get; set; }
        public string Origen { get; set; } = "EXPLICITO";
        public int CantidadCompras { get; set; }
        public bool SedeActualizadaPorHistorial { get; set; }
    }

    public class GuardarPreferenciasRequestDTO
    {
        public List<int> GenerosIds { get; set; } = new();
        public string FormatoPreferido { get; set; } = "2D - Subtitulada";
        public int? SedeHabitual { get; set; }
    }
}
