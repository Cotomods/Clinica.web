using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinica.Web.Models;

/// <summary>
/// Modelo de vista para el listado de usuarios en el panel de administración.
/// </summary>
public class UsuarioListaViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int? MedicoId { get; set; }
    public string? MedicoNombre { get; set; }
    public IList<string> Roles { get; set; } = new List<string>();
}

/// <summary>
/// Modelo de vista para la creación de un nuevo usuario con rol asignado.
/// </summary>
public class UsuarioCrearViewModel : IValidatableObject
{
    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    [Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).+$",
        ErrorMessage = "La contraseña debe tener al menos: una minúscula, una mayúscula, un número y un símbolo.")]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la contraseña.")]
    [DataType(DataType.Password)]
    [Compare("Password", ErrorMessage = "Las contraseñas no coinciden.")]
    [Display(Name = "Confirmar contraseña")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Médico asociado")]
    public int? MedicoId { get; set; }

    [MinLength(1, ErrorMessage = "Debe seleccionar un rol.")]
    [Display(Name = "Roles asignados")]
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

/// <summary>
/// Modelo de vista para la edición de un usuario existente.
/// </summary>
public class UsuarioEditarViewModel : IValidatableObject
{
    [Required]
    public string Id { get; set; } = string.Empty;

    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no tiene un formato válido.")]
    [Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Médico asociado")]
    public int? MedicoId { get; set; }

    [MinLength(1, ErrorMessage = "Debe seleccionar un rol.")]
    [Display(Name = "Roles asignados")]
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

// Aliases de compatibilidad para evitar roturas
public class UserListViewModel : UsuarioListaViewModel { }
public class UserCreateViewModel : UsuarioCrearViewModel { }
public class UserEditViewModel : UsuarioEditarViewModel { }
