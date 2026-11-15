using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Models.Api;

public class MedicoListDto
{
    public int MedicoId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string NombreCompleto => $"{Apellido} {Nombre}";
    public string Matricula { get; set; } = string.Empty;
    public int? EspecialidadId { get; set; }
    public string? EspecialidadNombre { get; set; }
}

public class MedicoCreateUpdateDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(100, ErrorMessage = "El apellido no puede superar los 100 caracteres.")]
    public string Apellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "La matrícula es obligatoria.")]
    [StringLength(20, ErrorMessage = "La matrícula no puede superar los 20 caracteres.")]
    public string Matricula { get; set; } = string.Empty;

    public int? EspecialidadId { get; set; }
}

public class EspecialidadDto
{
    public int EspecialidadId { get; set; }
    public string Nombre { get; set; } = string.Empty;
}

public class ConsultorioDto
{
    public int ConsultorioId { get; set; }
    public string Nombre { get; set; } = string.Empty;
}
