using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Features.ObrasSociales;

public class ObraSocialCreateUpdateDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "El código no puede superar los 20 caracteres.")]
    public string? Codigo { get; set; }
}
