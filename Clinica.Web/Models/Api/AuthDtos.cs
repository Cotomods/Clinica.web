using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Models.Api;

/// <summary>
/// Solicitud de inicio de sesión para la API.
/// </summary>
public class LoginRequestDto
{
    [Required(ErrorMessage = "El correo electrónico es obligatorio.")]
    [EmailAddress(ErrorMessage = "El formato del correo electrónico no es válido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; } = true;
}

/// <summary>
/// Datos del usuario autenticado que consume el cliente React.
/// </summary>
public class UserProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public IList<string> Roles { get; set; } = new List<string>();
    public int? MedicoId { get; set; }
    public string? MedicoNombre { get; set; }
}

/// <summary>
/// Respuesta general con mensaje de la API.
/// </summary>
public class ApiResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public object? Data { get; set; }

    public static ApiResponseDto Ok(string message, object? data = null)
        => new() { Success = true, Message = message, Data = data };

    public static ApiResponseDto Fail(string message)
        => new() { Success = false, Message = message };
}
