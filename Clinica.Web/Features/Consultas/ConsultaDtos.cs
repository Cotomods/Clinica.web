using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Features.Consultas;

public class ConsultaUpdateDto
{
    [Required(ErrorMessage = "El motivo de la consulta es obligatorio.")]
    public string MotivoConsulta { get; set; } = string.Empty;

    public string? Anamnesis { get; set; }
    public string? ExamenFisico { get; set; }
    public string? Indicaciones { get; set; }
    public string? NotasInternas { get; set; }
}

public class DiagnosticoCreateDto
{
    public string? Codigo { get; set; }

    [Required(ErrorMessage = "La descripción del diagnóstico es obligatoria.")]
    public string Descripcion { get; set; } = string.Empty;
}

public class RecetaCreateDto
{
    [Required(ErrorMessage = "El medicamento es obligatorio.")]
    public string Medicamento { get; set; } = string.Empty;

    public string? Dosis { get; set; }
    public string? Frecuencia { get; set; }
    public string? Duracion { get; set; }
}
