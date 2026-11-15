using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Models.Api;

public class PacienteListDto
{
    public int PacienteId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string NombreCompleto => $"{Apellido} {Nombre}";
    public string? TipoDocumento { get; set; }
    public string? NumeroDocumento { get; set; }
    public DateTime? FechaNacimiento { get; set; }
    public string? Telefono { get; set; }
    public string? Email { get; set; }
    public string? NumeroHistoriaClinica { get; set; }
    public int? ObraSocialId { get; set; }
    public string? ObraSocialNombre { get; set; }
}

public class PacienteDetalleDto : PacienteListDto
{
    public string? Direccion { get; set; }
}

public class PacienteCreateUpdateDto : IValidatableObject
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(100, ErrorMessage = "El apellido no puede superar los 100 caracteres.")]
    public string Apellido { get; set; } = string.Empty;

    [StringLength(10, ErrorMessage = "El tipo de documento no puede superar los 10 caracteres.")]
    public string? TipoDocumento { get; set; } = "DNI";

    [StringLength(30, ErrorMessage = "El número de documento no puede superar los 30 caracteres.")]
    public string? NumeroDocumento { get; set; }

    public DateTime? FechaNacimiento { get; set; }

    [StringLength(30, ErrorMessage = "El teléfono no puede superar los 30 caracteres.")]
    public string? Telefono { get; set; }

    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    public string? Email { get; set; }

    [StringLength(200, ErrorMessage = "La dirección no puede superar los 200 caracteres.")]
    public string? Direccion { get; set; }

    [StringLength(50, ErrorMessage = "El número de historia clínica no puede superar los 50 caracteres.")]
    public string? NumeroHistoriaClinica { get; set; }

    public int? ObraSocialId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FechaNacimiento.HasValue && FechaNacimiento.Value.Date > DateTime.Today)
        {
            yield return new ValidationResult(
                "La fecha de nacimiento no puede ser una fecha futura.",
                new[] { nameof(FechaNacimiento) });
        }
    }
}

public class PaginacionResultadoDto<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;
}
