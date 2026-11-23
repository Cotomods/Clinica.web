namespace Clinica.Web.Features.Bitacora;

public class BitacoraItemDto
{
    public int BitacoraId { get; set; }
    public string Usuario { get; set; } = string.Empty;
    public string Accion { get; set; } = string.Empty;
    public string? Detalle { get; set; }
    public DateTime Fecha { get; set; }
}
