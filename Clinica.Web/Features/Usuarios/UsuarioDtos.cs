using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Features.Usuarios;

public class UsuarioItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int? MedicoId { get; set; }
    public string? MedicoNombre { get; set; }
    public IList<string> Roles { get; set; } = new List<string>();
}

public class UsuarioRegistroDto : IValidatableObject
{
    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la contraseña.")]
    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public int? MedicoId { get; set; }

    [MinLength(1, ErrorMessage = "Debe seleccionar un rol.")]
    public List<string> SelectedRoles { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var rol = SelectedRoles?.FirstOrDefault();
        if (string.Equals(rol, "Medico", StringComparison.OrdinalIgnoreCase) && MedicoId == null)
        {
            yield return new ValidationResult(
                "Si el usuario tiene rol Médico, debe asociarse a un médico.",
                new[] { nameof(MedicoId) });
        }
    }
}

public class UsuarioEditarDto : IValidatableObject
{
    [Required(ErrorMessage = "El ID es obligatorio.")]
    public string Id { get; set; } = string.Empty;

    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    public string Email { get; set; } = string.Empty;

    public int? MedicoId { get; set; }

    [MinLength(1, ErrorMessage = "Debe seleccionar un rol.")]
    public List<string> SelectedRoles { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var rol = SelectedRoles?.FirstOrDefault();
        if (string.Equals(rol, "Medico", StringComparison.OrdinalIgnoreCase) && MedicoId == null)
        {
            yield return new ValidationResult(
                "Si el usuario tiene rol Médico, debe asociarse a un médico.",
                new[] { nameof(MedicoId) });
        }
    }
}

public class CambiarPasswordDto
{
    [Required(ErrorMessage = "La contraseña actual es obligatoria.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la nueva contraseña.")]
    [Compare("NewPassword", ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
